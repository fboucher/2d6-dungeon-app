namespace c5m._2d6Dungeon.Mobile.Tests;

/// <summary>The app's source folder, for rules that only the source files can show.</summary>
internal static class MobileSources
{
    public static string SourceRoot { get; } = FindSourceRoot();

    public static string App { get; } = Path.Combine(SourceRoot, "2d6-dungeon.Mobile");

    public static string WebRoot { get; } = Path.Combine(App, "wwwroot");

    public static string Read(params string[] pathInApp) => File.ReadAllText(Path.Combine([App, .. pathInApp]));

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
