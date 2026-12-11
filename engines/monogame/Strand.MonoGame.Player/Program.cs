using System;
using System.Globalization;
using System.IO;
using Strand.MonoGame;

const string Usage = @"strand-play: plays a Strand scene file (strand.scene/0) with MonoGame.

Usage: strand-play <scene.json> [options]

  --size WxH          window size (default 1280x720)
  --frames N          quit after N frames
  --capture FILE.png  save a screenshot after the last frame (with --frames) or at --capture-frame
  --capture-frame N   frame of the screenshot
  --press KEY@N[:M]   hold a key from frame N for M frames (default 4), such as --press k@60
  --fixed             frames of exactly 1/60 s (repeatable runs)
  --mute              no sound
  --strict            exit with code 1 when an error was logged (for CI)";

if (args.Length == 0 || args[0] == "-h" || args[0] == "--help")
{
    Console.WriteLine(Usage);
    return args.Length == 0 ? 1 : 0;
}

var options = new StageGameOptions();
string? scene = null;
bool strict = false;
try
{
    for (int i = 0; i < args.Length; i++)
    {
        string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"{args[i]} needs a value");
        switch (args[i])
        {
            case "--size":
                var parts = Next().Split('x');
                options.Width = int.Parse(parts[0], CultureInfo.InvariantCulture);
                options.Height = int.Parse(parts[1], CultureInfo.InvariantCulture);
                break;
            case "--frames": options.QuitAfter = int.Parse(Next(), CultureInfo.InvariantCulture); break;
            case "--capture": options.CapturePath = Path.GetFullPath(Next()); break;
            case "--capture-frame": options.CaptureFrame = int.Parse(Next(), CultureInfo.InvariantCulture); break;
            case "--fixed": options.FixedStep = true; break;
            case "--mute": options.Mute = true; break;
            case "--strict": strict = true; break;
            case "--press":
                var press = Next();
                int at = press.LastIndexOf('@');
                if (at <= 0) throw new ArgumentException("--press takes KEY@FRAME[:FRAMES], such as k@60");
                var when = press.Substring(at + 1).Split(':');
                options.Presses.Add((press.Substring(0, at), int.Parse(when[0], CultureInfo.InvariantCulture),
                    when.Length > 1 ? int.Parse(when[1], CultureInfo.InvariantCulture) : 4));
                break;
            default:
                if (args[i].StartsWith("--", StringComparison.Ordinal)) throw new ArgumentException($"unknown option {args[i]}");
                scene = args[i];
                break;
        }
    }
    if (scene == null) throw new ArgumentException("give a scene file");
    if (!File.Exists(scene)) throw new ArgumentException($"there is no file at {scene}");
}
catch (Exception e) when (e is ArgumentException || e is FormatException || e is IndexOutOfRangeException)
{
    Console.Error.WriteLine("strand-play: " + e.Message);
    Console.Error.WriteLine(Usage);
    return 2;
}

using var game = new StageGame(scene, options);
game.Run();
if (strict && game.Errors > 0)
{
    Console.Error.WriteLine($"strand-play: {game.Errors} error(s)");
    return 1;
}
return 0;
