using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;

/// <summary>
/// Rider only resolves a package's types when that package's project is in the solution, and the
/// generated solution leaves them out. Adds every project the game's runtime projects reference, after
/// each script reload.
/// </summary>
[InitializeOnLoad]
static class SolutionPackageProjects {
    static SolutionPackageProjects() => EditorApplication.delayCall += Add;

    static void Add() {
        var root = Directory.GetCurrentDirectory();
        var solution = Path.Combine(root, Path.GetFileName(root) + ".slnx");
        if (!File.Exists(solution)) return;

        var text = File.ReadAllText(solution);
        var listed = Regex.Matches(text, "<Project Path=\"([^\"]+)\"").Cast<Match>()
            .Select(match => match.Groups[1].Value.Replace('\\', '/')).ToList();
        var known = new HashSet<string>(listed);
        var missing = new SortedSet<string>();

        // Editor projects are skipped: they reference nearly every package, tests included.
        foreach (var project in listed.Where(path => path.StartsWith("Assets/") && !path.Contains("-Editor"))) {
            var file = Path.Combine(root, project);
            if (!File.Exists(file)) continue;
            foreach (Match reference in Regex.Matches(File.ReadAllText(file), "<ProjectReference Include=\"([^\"]+)\"")) {
                var full = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file), reference.Groups[1].Value));
                var relative = Path.GetRelativePath(root, full).Replace('\\', '/');
                if (File.Exists(full) && !known.Contains(relative)) missing.Add(relative);
            }
        }

        var end = text.LastIndexOf("</Solution>", System.StringComparison.Ordinal);
        if (missing.Count == 0 || end < 0) return;
        var lines = string.Concat(missing.Select(path => $"  <Project Path=\"{path}\" />\n"));
        File.WriteAllText(solution, text.Insert(end, lines));
    }
}
