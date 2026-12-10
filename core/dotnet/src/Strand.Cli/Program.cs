using System;
using System.Globalization;
using System.IO;
using Strand.Catalog;
using Strand.Conformance;
using Strand.Documents;
using Strand.Runtime;

namespace Strand.Cli
{
    static class Program
    {
        const string Usage = @"Strand command line

  strand conformance [casesDir]     Run the conformance suite (default: conformance/cases of the repo)
  strand validate <file>...          Validate Event documents
  strand catalog                     Print the node catalog as JSON
  strand run <file> [--command name] [--ticks n] [--dt seconds]
                                     Run an Event and print its trace";

        static int Main(string[] args)
        {
            if (args.Length == 0) { Console.WriteLine(Usage); return 2; }
            try
            {
                switch (args[0])
                {
                    case "conformance": return Conformance(args.Length > 1 ? args[1] : FindCasesDir());
                    case "validate": return Validate(args);
                    case "catalog": Console.WriteLine(CatalogJson.Export(NodeCatalog.CreateCore())); return 0;
                    case "run": return RunEvent(args);
                    default: Console.WriteLine(Usage); return 2;
                }
            }
            catch (Exception e)
            {
                Console.Error.WriteLine(e.Message);
                return 1;
            }
        }

        static int Conformance(string dir)
        {
            int passed = 0, failed = 0;
            var verbose = Environment.GetEnvironmentVariable("VERBOSE") != null;
            foreach (var file in ConformanceRunner.FindCases(dir))
            {
                var result = ConformanceRunner.RunFile(file);
                if (result.Passed) { passed++; Console.WriteLine("PASS " + result.Id); continue; }
                failed++;
                Console.WriteLine($"FAIL {result.Id} ({Path.GetRelativePath(dir, file)})");
                for (int i = 0; i < Math.Min(5, result.Failures.Count); i++) Console.WriteLine("   " + result.Failures[i]);
                if (verbose) foreach (var e in result.Observed) Console.WriteLine("     " + e);
            }
            Console.WriteLine($"\n{passed} passed, {failed} failed");
            return failed == 0 ? 0 : 1;
        }

        static int Validate(string[] args)
        {
            var catalog = NodeCatalog.CreateCore();
            int invalid = 0;
            for (int i = 1; i < args.Length; i++)
            {
                var problems = Validator.Validate(EventDocument.Parse(File.ReadAllText(args[i])), catalog);
                if (problems.Count == 0) { Console.WriteLine($"{args[i]}: valid"); continue; }
                invalid++;
                Console.WriteLine($"{args[i]}: {problems.Count} problem(s)");
                foreach (var p in problems) Console.WriteLine("   " + p);
            }
            return invalid == 0 ? 0 : 1;
        }

        static int RunEvent(string[] args)
        {
            if (args.Length < 2) { Console.WriteLine(Usage); return 2; }
            string? command = null;
            int ticks = 0;
            double dt = 1.0 / 60;
            for (int i = 2; i < args.Length - 1; i++)
            {
                switch (args[i])
                {
                    case "--command": command = args[++i]; break;
                    case "--ticks": ticks = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
                    case "--dt": dt = double.Parse(args[++i], CultureInfo.InvariantCulture); break;
                }
            }
            var host = new Host { Tracer = e => Console.WriteLine(e) };
            var ev = host.Load(File.ReadAllText(args[1]));
            if (command != null) ev.SendCommand(command);
            for (int i = 0; i < ticks; i++) host.Tick(dt);
            return 0;
        }

        static string FindCasesDir()
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null)
            {
                var candidate = Path.Combine(dir.FullName, "conformance", "cases");
                if (Directory.Exists(candidate)) return candidate;
                dir = dir.Parent;
            }
            throw new DirectoryNotFoundException("conformance/cases not found; pass the directory");
        }
    }
}
