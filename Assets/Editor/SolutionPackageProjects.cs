using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;

/// <summary>
/// Rider cannot resolve some SDKs' types unless their projects are in the solution, and the generated
/// solution leaves them out. Adds those projects after each script reload. Only the SDKs listed here:
/// the game's projects reference every package, and adding all of them brings in test projects that
/// fail to build.
/// </summary>
[InitializeOnLoad]
static class SolutionPackageProjects {
    static readonly string[] Sdks = { "com.google.play.", "com.unity.purchasing@", "com.unity.services.levelplay@", "/NetStats/Runtime/" };

    static SolutionPackageProjects() => EditorApplication.delayCall += Add;

    static void Add() {
        var root = Directory.GetCurrentDirectory();
        var solution = Path.Combine(root, Path.GetFileName(root) + ".slnx");
        if (!File.Exists(solution)) return;

        var text = File.ReadAllText(solution);
        var known = new HashSet<string>(Regex.Matches(text, "<Project Path=\"([^\"]+)\"").Cast<Match>()
            .Select(match => match.Groups[1].Value.Replace('\\', '/')));
        var missing = Directory.GetDirectories(Path.Combine(root, "Library", "PackageCache"))
            .SelectMany(folder => Directory.GetFiles(folder, "*.gen.csproj", SearchOption.AllDirectories))
            .Select(file => Path.GetRelativePath(root, file).Replace('\\', '/'))
            .Where(path => Sdks.Any(path.Contains) && !path.Contains("Tests") && !known.Contains(path))
            .OrderBy(path => path, System.StringComparer.Ordinal).ToList();

        var end = text.LastIndexOf("</Solution>", System.StringComparison.Ordinal);
        if (missing.Count == 0 || end < 0) return;
        var lines = string.Concat(missing.Select(path => $"  <Project Path=\"{path}\" />\n"));
        File.WriteAllText(solution, text.Insert(end, lines));
    }
}
