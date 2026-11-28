namespace c5m._2d6Dungeon.UI.Tests;

/// <summary>The library's source folder, for rules that only the source files can show.</summary>
internal static class UiSources
{
    public static string SourceRoot { get; } = FindSourceRoot();

    public static string Library { get; } = Path.Combine(SourceRoot, "2d6-dungeon.UI");

    public static string WebRoot { get; } = Path.Combine(Library, "wwwroot");

    public static IEnumerable<string> Files(string project, params string[] extensions) =>
        Directory.EnumerateFiles(Path.Combine(SourceRoot, project), "*", SearchOption.AllDirectories)
            .Where(file => extensions.Contains(Path.GetExtension(file)))
            .Where(file => !Path.GetRelativePath(SourceRoot, file)
                .Split(Path.DirectorySeparatorChar)
                .Any(part => part is "bin" or "obj"));

    private static string FindSourceRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "2d6-dungeon-client.sln")))
            {
                return folder.FullName;
            }
        }

        throw new InvalidOperationException($"No source folder above '{AppContext.BaseDirectory}'.");
    }
}
