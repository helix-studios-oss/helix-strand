//! Reading and writing documents on disk.

use std::fs;
use std::io::Write;
use std::path::{Path, PathBuf};

use serde::Serialize;

/// A document read from disk, as the editor gets it.
#[derive(Debug, Clone, Serialize, PartialEq, Eq)]
#[serde(rename_all = "camelCase")]
pub struct DesktopFile {
    pub path: String,
    pub name: String,
    pub text: String,
}

/// Where a document was saved.
#[derive(Debug, Clone, Serialize, PartialEq, Eq)]
#[serde(rename_all = "camelCase")]
pub struct SavedFile {
    pub path: String,
    pub name: String,
}

/// Biggest document the editor opens. Scene files and Event documents are a few hundred KB at most.
pub const MAX_BYTES: u64 = 32 * 1024 * 1024;

pub fn file_name(path: &Path) -> String {
    path.file_name().map(|n| n.to_string_lossy().into_owned()).unwrap_or_else(|| path.to_string_lossy().into_owned())
}

pub fn read(path: &Path) -> Result<DesktopFile, String> {
    let meta = fs::metadata(path).map_err(|e| format!("Could not open {}: {e}", path.display()))?;
    if !meta.is_file() {
        return Err(format!("{} is not a file.", path.display()));
    }
    if meta.len() > MAX_BYTES {
        return Err(format!("{} is too big for a Strand document ({} MB).", file_name(path), meta.len() / (1024 * 1024)));
    }
    let bytes = fs::read(path).map_err(|e| format!("Could not read {}: {e}", path.display()))?;
    let text = String::from_utf8(bytes).map_err(|_| format!("{} is not UTF-8 text.", file_name(path)))?;
    // A byte order mark is valid in a file but not in JSON.
    let text = text.strip_prefix('\u{feff}').map(str::to_owned).unwrap_or(text);
    Ok(DesktopFile { path: path.to_string_lossy().into_owned(), name: file_name(path), text })
}

/// Writes the whole text next to the target, then renames it over the target, so a failed write never
/// leaves half a file.
pub fn write(path: &Path, text: &str) -> Result<SavedFile, String> {
    let dir = path.parent().filter(|d| !d.as_os_str().is_empty()).map(Path::to_path_buf).unwrap_or_else(|| PathBuf::from("."));
    let temp = dir.join(format!(".{}.strand-save", file_name(path)));
    let result = (|| -> std::io::Result<()> {
        let mut f = fs::File::create(&temp)?;
        f.write_all(text.as_bytes())?;
        f.sync_all()?;
        drop(f);
        fs::rename(&temp, path)
    })();
    if let Err(e) = result {
        let _ = fs::remove_file(&temp);
        return Err(format!("Could not save {}: {e}", path.display()));
    }
    Ok(SavedFile { path: path.to_string_lossy().into_owned(), name: file_name(path) })
}

/// Adds .json when a name typed in the save dialog has no extension.
pub fn with_json_extension(path: PathBuf) -> PathBuf {
    if path.extension().is_some() {
        path
    } else {
        let mut s = path.into_os_string();
        s.push(".json");
        PathBuf::from(s)
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn writes_and_reads_back() {
        let dir = tempfile::tempdir().unwrap();
        let path = dir.path().join("door.scene.json");
        let saved = write(&path, "{\"format\":\"strand.scene/0\"}\n").unwrap();
        assert_eq!(saved.name, "door.scene.json");
        let read = read(&path).unwrap();
        assert_eq!(read.text, "{\"format\":\"strand.scene/0\"}\n");
        assert_eq!(read.name, "door.scene.json");
        assert_eq!(read.path, path.to_string_lossy());
        // No temporary file is left behind.
        assert_eq!(fs::read_dir(dir.path()).unwrap().count(), 1);
    }

    #[test]
    fn overwrites_an_existing_file() {
        let dir = tempfile::tempdir().unwrap();
        let path = dir.path().join("a.json");
        fs::write(&path, "old text that is longer than the new one").unwrap();
        write(&path, "{}").unwrap();
        assert_eq!(fs::read_to_string(&path).unwrap(), "{}");
    }

    #[test]
    fn drops_a_byte_order_mark() {
        let dir = tempfile::tempdir().unwrap();
        let path = dir.path().join("bom.json");
        fs::write(&path, "\u{feff}{}").unwrap();
        assert_eq!(read(&path).unwrap().text, "{}");
    }

    #[test]
    fn explains_missing_and_binary_files() {
        let dir = tempfile::tempdir().unwrap();
        assert!(read(&dir.path().join("nope.json")).unwrap_err().starts_with("Could not open"));
        assert!(read(dir.path()).unwrap_err().ends_with("is not a file."));
        let bin = dir.path().join("bin.json");
        fs::write(&bin, [0xff, 0xfe, 0x00]).unwrap();
        assert!(read(&bin).unwrap_err().ends_with("is not UTF-8 text."));
    }

    #[test]
    fn save_errors_name_the_file() {
        let dir = tempfile::tempdir().unwrap();
        let path = dir.path().join("missing-folder").join("a.json");
        assert!(write(&path, "{}").unwrap_err().starts_with("Could not save"));
    }

    #[test]
    fn adds_json_only_without_an_extension() {
        assert_eq!(with_json_extension(PathBuf::from("level")), PathBuf::from("level.json"));
        assert_eq!(with_json_extension(PathBuf::from("level.scene.json")), PathBuf::from("level.scene.json"));
    }
}
