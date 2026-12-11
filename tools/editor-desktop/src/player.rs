//! Play: finds a Strand Stage player (MonoGame's strand-play or Strand for LÖVE), starts it on a scene
//! file and reports its output and exit.

use std::ffi::{OsStr, OsString};
use std::io::{BufRead, BufReader, Read};
use std::path::{Path, PathBuf};
use std::process::{Child, Command, Stdio};
use std::sync::atomic::{AtomicU64, Ordering};
use std::sync::mpsc;
use std::sync::{Arc, Mutex};
use std::thread;
use std::time::Duration;

use serde::{Deserialize, Serialize};

#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "lowercase")]
pub enum PlayerKind {
    Monogame,
    Love,
}

impl PlayerKind {
    pub const ALL: [PlayerKind; 2] = [PlayerKind::Monogame, PlayerKind::Love];

    pub fn title(self) -> &'static str {
        match self {
            PlayerKind::Monogame => "MonoGame",
            PlayerKind::Love => "LÖVE",
        }
    }
}

/// What Play can use, for the editor's player menu.
#[derive(Debug, Clone, Serialize, PartialEq, Eq)]
#[serde(rename_all = "camelCase")]
pub struct PlayerInfo {
    pub id: PlayerKind,
    pub title: String,
    pub available: bool,
    /// The program it runs, or what is missing.
    pub detail: String,
}

/// A command line ready to start.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Launch {
    pub program: PathBuf,
    pub args: Vec<OsString>,
    pub cwd: PathBuf,
}

/// Where players are looked for. Tests pass their own.
pub struct Lookup<'a> {
    /// The app's resource folder: bundles put players in players/monogame and players/love there.
    pub resources: Option<PathBuf>,
    /// The repository, for builds run from a clone (debug builds only).
    pub repo: Option<PathBuf>,
    pub var: &'a dyn Fn(&str) -> Option<OsString>,
}

impl Lookup<'_> {
    fn env_path(&self, name: &str) -> Option<PathBuf> {
        (self.var)(name).filter(|v| !v.is_empty()).map(PathBuf::from)
    }

    fn resource(&self, rel: &str) -> Option<PathBuf> {
        self.resources.as_ref().map(|r| r.join(rel)).filter(|p| p.exists())
    }
}

fn exe(name: &str) -> String {
    if cfg!(windows) {
        format!("{name}.exe")
    } else {
        name.to_owned()
    }
}

/// Finds a program on PATH (with .exe on Windows).
pub fn find_in_path(name: &str, path_var: Option<&OsStr>) -> Option<PathBuf> {
    let file = exe(name);
    std::env::split_paths(path_var?).map(|dir| dir.join(&file)).find(|p| p.is_file())
}

/// The program (and the arguments before the scene) for a player, or why there is none.
pub fn resolve(kind: PlayerKind, at: &Lookup) -> Result<(PathBuf, Vec<OsString>), String> {
    let path_var = (at.var)("PATH");
    match kind {
        PlayerKind::Monogame => {
            let mut candidates: Vec<PathBuf> = Vec::new();
            candidates.extend(at.env_path("STRAND_PLAY"));
            candidates.extend(at.resource(&format!("players/monogame/{}", exe("strand-play"))));
            if let Some(repo) = &at.repo {
                for config in ["Release", "Debug"] {
                    candidates.push(repo.join("engines/monogame/Strand.MonoGame.Player/bin").join(config).join("net8.0").join(exe("strand-play")));
                }
            }
            candidates.extend(find_in_path("strand-play", path_var.as_deref()));
            candidates.into_iter().find(|p| p.is_file()).map(|p| (p, Vec::new())).ok_or_else(|| {
                "strand-play was not found: set STRAND_PLAY to its path, or put it on PATH (dotnet tool install -g Strand.MonoGame.Player).".to_owned()
            })
        }
        PlayerKind::Love => {
            let mut programs: Vec<PathBuf> = Vec::new();
            programs.extend(at.env_path("STRAND_LOVE"));
            // lovec is the console build on Windows: its output reaches the editor.
            programs.extend(at.resource(&format!("players/love/{}", exe("lovec"))));
            programs.extend(at.resource(&format!("players/love/{}", exe("love"))));
            programs.extend(find_in_path("lovec", path_var.as_deref()));
            programs.extend(find_in_path("love", path_var.as_deref()));
            if cfg!(windows) {
                for var in ["ProgramFiles", "ProgramFiles(x86)"] {
                    if let Some(dir) = at.env_path(var) {
                        programs.push(dir.join("LOVE").join("lovec.exe"));
                        programs.push(dir.join("LOVE").join("love.exe"));
                    }
                }
            }
            let program = programs
                .into_iter()
                .find(|p| p.is_file())
                .ok_or_else(|| "LÖVE 11.5 was not found: install it from love2d.org, or set STRAND_LOVE to love's path.".to_owned())?;
            let mut games: Vec<PathBuf> = Vec::new();
            games.extend(at.env_path("STRAND_LOVE_GAME"));
            games.extend(at.resource("players/love/strand.love"));
            if let Some(repo) = &at.repo {
                games.push(repo.join("engines/love"));
            }
            let game = games
                .into_iter()
                .find(|p| p.exists())
                .ok_or_else(|| "Strand for LÖVE (strand.love) was not found: set STRAND_LOVE_GAME to the .love file or the engines/love folder.".to_owned())?;
            Ok((program, vec![game.into_os_string()]))
        }
    }
}

pub fn list(at: &Lookup) -> Vec<PlayerInfo> {
    PlayerKind::ALL
        .iter()
        .map(|&kind| match resolve(kind, at) {
            Ok((program, _)) => PlayerInfo { id: kind, title: kind.title().to_owned(), available: true, detail: program.to_string_lossy().into_owned() },
            Err(why) => PlayerInfo { id: kind, title: kind.title().to_owned(), available: false, detail: why },
        })
        .collect()
}

/// The command that plays a scene: run from the scene's folder, so its relative asset paths work.
pub fn launch(kind: PlayerKind, scene: &Path, at: &Lookup) -> Result<Launch, String> {
    if !scene.is_file() {
        return Err(format!("There is no scene file at {}.", scene.display()));
    }
    let (program, mut args) = resolve(kind, at)?;
    args.push(scene.as_os_str().to_owned());
    let cwd = scene.parent().filter(|d| !d.as_os_str().is_empty()).map(Path::to_path_buf).unwrap_or_else(|| PathBuf::from("."));
    Ok(Launch { program, args, cwd })
}

/// Sent to the editor while a player runs.
#[derive(Debug, Clone, Serialize, PartialEq, Eq)]
#[serde(rename_all = "camelCase", tag = "type")]
pub enum PlayerEvent {
    Output { run: u64, stream: &'static str, line: String },
    Exit { run: u64, code: Option<i32>, stopped: bool },
}

pub type Sink = Arc<dyn Fn(PlayerEvent) + Send + Sync>;

struct Run {
    id: u64,
    child: Child,
}

/// Runs one player at a time.
#[derive(Default)]
pub struct Runner {
    current: Arc<Mutex<Option<Run>>>,
    next: AtomicU64,
}

impl Runner {
    /// Stops the running player, if any, and starts this one. Returns the run's id.
    pub fn start(&self, launch: &Launch, sink: Sink) -> Result<u64, String> {
        self.stop(&sink);
        let mut cmd = Command::new(&launch.program);
        cmd.args(&launch.args).current_dir(&launch.cwd).stdin(Stdio::null()).stdout(Stdio::piped()).stderr(Stdio::piped());
        #[cfg(windows)]
        {
            use std::os::windows::process::CommandExt;
            // CREATE_NO_WINDOW: no console window for strand-play and lovec; the game window still opens.
            cmd.creation_flags(0x0800_0000);
        }
        let mut child = cmd.spawn().map_err(|e| format!("Could not start {}: {e}", launch.program.display()))?;
        let id = self.next.fetch_add(1, Ordering::SeqCst) + 1;

        let (done_tx, done_rx) = mpsc::channel::<()>();
        let mut readers = 0;
        if let Some(out) = child.stdout.take() {
            readers += 1;
            spawn_reader(out, "stdout", id, sink.clone(), done_tx.clone());
        }
        if let Some(err) = child.stderr.take() {
            readers += 1;
            spawn_reader(err, "stderr", id, sink.clone(), done_tx.clone());
        }
        drop(done_tx);
        *self.current.lock().unwrap() = Some(Run { id, child });

        let current = Arc::clone(&self.current);
        thread::spawn(move || loop {
            thread::sleep(Duration::from_millis(100));
            let code = {
                let mut guard = current.lock().unwrap();
                match guard.as_mut() {
                    Some(run) if run.id == id => match run.child.try_wait() {
                        Ok(Some(status)) => {
                            *guard = None;
                            Some(status.code())
                        }
                        Ok(None) => None,
                        Err(_) => {
                            *guard = None;
                            Some(None)
                        }
                    },
                    // Stopped (or replaced): stop() already said so.
                    _ => return,
                }
            };
            if let Some(code) = code {
                // Let the readers pass on the last lines before saying it ended.
                for _ in 0..readers {
                    if done_rx.recv_timeout(Duration::from_secs(1)).is_err() {
                        break;
                    }
                }
                sink(PlayerEvent::Exit { run: id, code, stopped: false });
                return;
            }
        });
        Ok(id)
    }

    /// Ends the running player. Returns false when nothing was running.
    pub fn stop(&self, sink: &Sink) -> bool {
        let run = self.current.lock().unwrap().take();
        match run {
            Some(mut run) => {
                let _ = run.child.kill();
                let code = run.child.wait().ok().and_then(|s| s.code());
                sink(PlayerEvent::Exit { run: run.id, code, stopped: true });
                true
            }
            None => false,
        }
    }

    #[cfg(test)]
    pub fn running(&self) -> Option<u64> {
        self.current.lock().unwrap().as_ref().map(|r| r.id)
    }
}

fn spawn_reader(stream: impl Read + Send + 'static, name: &'static str, run: u64, sink: Sink, done: mpsc::Sender<()>) {
    thread::spawn(move || {
        let mut reader = BufReader::new(stream);
        let mut buf = Vec::new();
        loop {
            buf.clear();
            match reader.read_until(b'\n', &mut buf) {
                Ok(0) | Err(_) => break,
                Ok(_) => {
                    let line = String::from_utf8_lossy(&buf).trim_end_matches(['\r', '\n']).to_owned();
                    sink(PlayerEvent::Output { run, stream: name, line });
                }
            }
        }
        let _ = done.send(());
    });
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::collections::HashMap;
    use std::fs;

    fn touch(path: &Path) {
        fs::create_dir_all(path.parent().unwrap()).unwrap();
        fs::write(path, "").unwrap();
    }

    fn lookup<'a>(resources: Option<PathBuf>, vars: &'a dyn Fn(&str) -> Option<OsString>) -> Lookup<'a> {
        Lookup { resources, repo: None, var: vars }
    }

    #[test]
    fn bundled_players_are_found_in_resources() {
        let dir = tempfile::tempdir().unwrap();
        let res = dir.path().to_path_buf();
        touch(&res.join("players/monogame").join(exe("strand-play")));
        touch(&res.join("players/love").join(exe("lovec")));
        touch(&res.join("players/love/strand.love"));
        let none = |_: &str| None;
        let at = lookup(Some(res.clone()), &none);
        let (program, args) = resolve(PlayerKind::Monogame, &at).unwrap();
        assert_eq!(program, res.join("players/monogame").join(exe("strand-play")));
        assert!(args.is_empty());
        let (program, args) = resolve(PlayerKind::Love, &at).unwrap();
        assert_eq!(program, res.join("players/love").join(exe("lovec")));
        assert_eq!(args, vec![res.join("players/love/strand.love").into_os_string()]);
        assert!(list(&at).iter().all(|p| p.available));
    }

    #[test]
    fn environment_variables_win() {
        let dir = tempfile::tempdir().unwrap();
        let mine = dir.path().join("my-play");
        touch(&mine);
        touch(&dir.path().join("players/monogame").join(exe("strand-play")));
        let vars: HashMap<&str, OsString> = HashMap::from([("STRAND_PLAY", mine.clone().into_os_string())]);
        let var = |k: &str| vars.get(k).cloned();
        let at = lookup(Some(dir.path().to_path_buf()), &var);
        assert_eq!(resolve(PlayerKind::Monogame, &at).unwrap().0, mine);
    }

    #[test]
    fn players_on_path_are_found() {
        let dir = tempfile::tempdir().unwrap();
        touch(&dir.path().join(exe("strand-play")));
        touch(&dir.path().join(exe("love")));
        let game = dir.path().join("game");
        fs::create_dir(&game).unwrap();
        let vars: HashMap<&str, OsString> = HashMap::from([("PATH", dir.path().as_os_str().to_owned()), ("STRAND_LOVE_GAME", game.clone().into_os_string())]);
        let var = |k: &str| vars.get(k).cloned();
        let at = lookup(None, &var);
        assert_eq!(resolve(PlayerKind::Monogame, &at).unwrap().0, dir.path().join(exe("strand-play")));
        let (program, args) = resolve(PlayerKind::Love, &at).unwrap();
        assert_eq!(program, dir.path().join(exe("love")));
        assert_eq!(args, vec![game.into_os_string()]);
    }

    #[test]
    fn missing_players_say_what_to_do() {
        let none = |_: &str| None;
        let at = lookup(None, &none);
        let players = list(&at);
        assert_eq!(players.len(), 2);
        assert!(players.iter().all(|p| !p.available));
        assert!(players[0].detail.contains("STRAND_PLAY"));
        assert!(players[1].detail.contains("love2d.org"));
    }

    #[test]
    fn launch_runs_from_the_scene_folder() {
        let dir = tempfile::tempdir().unwrap();
        let play = dir.path().join("bin").join(exe("strand-play"));
        touch(&play);
        let scene = dir.path().join("levels").join("one.scene.json");
        touch(&scene);
        let vars: HashMap<&str, OsString> = HashMap::from([("STRAND_PLAY", play.clone().into_os_string())]);
        let var = |k: &str| vars.get(k).cloned();
        let at = lookup(None, &var);
        let l = launch(PlayerKind::Monogame, &scene, &at).unwrap();
        assert_eq!(l.program, play);
        assert_eq!(l.args, vec![scene.clone().into_os_string()]);
        assert_eq!(l.cwd, dir.path().join("levels"));
        assert!(launch(PlayerKind::Monogame, &dir.path().join("nope.json"), &at).unwrap_err().starts_with("There is no scene file"));
    }

    fn collect() -> (Sink, Arc<Mutex<Vec<PlayerEvent>>>) {
        let events = Arc::new(Mutex::new(Vec::new()));
        let e = Arc::clone(&events);
        (Arc::new(move |ev| e.lock().unwrap().push(ev)), events)
    }

    fn wait_for(events: &Arc<Mutex<Vec<PlayerEvent>>>, what: impl Fn(&[PlayerEvent]) -> bool) {
        for _ in 0..100 {
            if what(&events.lock().unwrap()) {
                return;
            }
            thread::sleep(Duration::from_millis(50));
        }
        panic!("timed out; events: {:?}", events.lock().unwrap());
    }

    #[cfg(unix)]
    fn script(dir: &Path, body: &str) -> PathBuf {
        use std::os::unix::fs::PermissionsExt;
        let path = dir.join("player.sh");
        fs::write(&path, format!("#!/bin/sh\n{body}\n")).unwrap();
        fs::set_permissions(&path, fs::Permissions::from_mode(0o755)).unwrap();
        path
    }

    #[cfg(unix)]
    #[test]
    fn reports_output_and_exit_code() {
        let dir = tempfile::tempdir().unwrap();
        let program = script(dir.path(), "echo \"playing $1 in $(pwd)\"; echo oops >&2; exit 3");
        let runner = Runner::default();
        let (sink, events) = collect();
        let launch = Launch { program, args: vec!["scene.json".into()], cwd: dir.path().to_path_buf() };
        let run = runner.start(&launch, sink).unwrap();
        wait_for(&events, |e| e.iter().any(|ev| matches!(ev, PlayerEvent::Exit { .. })));
        let events = events.lock().unwrap();
        let cwd = dir.path().canonicalize().unwrap();
        assert!(events.contains(&PlayerEvent::Output { run, stream: "stdout", line: format!("playing scene.json in {}", cwd.display()) }), "{events:?}");
        assert!(events.contains(&PlayerEvent::Output { run, stream: "stderr", line: "oops".into() }));
        assert_eq!(events.last(), Some(&PlayerEvent::Exit { run, code: Some(3), stopped: false }));
        assert_eq!(runner.running(), None);
    }

    #[cfg(unix)]
    #[test]
    fn stop_ends_the_player_and_play_replaces_it() {
        let dir = tempfile::tempdir().unwrap();
        let program = script(dir.path(), "echo started; exec sleep 30");
        let runner = Runner::default();
        let (sink, events) = collect();
        let launch = Launch { program, args: vec![], cwd: dir.path().to_path_buf() };
        let first = runner.start(&launch, sink.clone()).unwrap();
        wait_for(&events, |e| e.iter().any(|ev| matches!(ev, PlayerEvent::Output { .. })));
        let second = runner.start(&launch, sink.clone()).unwrap();
        assert_ne!(first, second);
        assert!(events.lock().unwrap().iter().any(|ev| matches!(ev, PlayerEvent::Exit { run, stopped: true, .. } if *run == first)));
        assert_eq!(runner.running(), Some(second));
        assert!(runner.stop(&sink));
        assert!(!runner.stop(&sink));
        assert_eq!(runner.running(), None);
        thread::sleep(Duration::from_millis(300));
        // The watcher of a stopped run does not report a second exit.
        let exits = events.lock().unwrap().iter().filter(|ev| matches!(ev, PlayerEvent::Exit { .. })).count();
        assert_eq!(exits, 2);
    }
}
