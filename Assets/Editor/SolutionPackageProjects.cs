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
        var listed = Regex.Matches(text, "<Project Path=\"([^\"]+)\"").Cast<Match>()
            .Select(match => match.Groups[1].Value.Replace('\\', '/')).ToList();
        var known = new HashSet<string>(listed);
        var missing = new SortedSet<string>();

        // Within a package some references are by file name alone.
        var cache = Path.Combine(root, "Library", "PackageCache");
        var byName = Directory.GetDirectories(cache).Where(folder => Sdks.Any((folder.Replace('\\', '/') + "/").Contains))
            .SelectMany(folder => Directory.GetFiles(folder, "*.gen.csproj", SearchOption.AllDirectories))
            .ToLookup(Path.GetFileName);

        // SDK projects reference each other, so theirs are followed too.
        var queue = new Queue<string>(listed.Where(path => path.StartsWith("Assets/") || Sdks.Any(path.Contains)));
        while (queue.Count > 0) {
            var file = Path.Combine(root, queue.Dequeue());
            if (!File.Exists(file)) continue;
            foreach (Match reference in Regex.Matches(File.ReadAllText(file), "<(?:Upm)?ProjectReference Include=\"([^\"]+)\"")) {
                var include = reference.Groups[1].Value;
                var full = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file), include));
                if (!File.Exists(full)) full = byName[include].FirstOrDefault() ?? full;
                var relative = Path.GetRelativePath(root, full).Replace('\\', '/');
                if (!File.Exists(full) || !Sdks.Any(relative.Contains) || !known.Add(relative)) continue;
                missing.Add(relative);
                queue.Enqueue(relative);
            }
        }

        var end = text.LastIndexOf("</Solution>", System.StringComparison.Ordinal);
        if (missing.Count == 0 || end < 0) return;
        var lines = string.Concat(missing.Select(path => $"  <Project Path=\"{path}\" />\n"));
        File.WriteAllText(solution, text.Insert(end, lines));
    }
}
