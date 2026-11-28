using System.Reflection;

namespace c5m._2d6Dungeon.UI;

public static class AppVersion
{
    /// <summary>The version to display for the host app built as <paramref name="assembly"/>.</summary>
    public static string From(Assembly assembly)
    {
        var infoVersion = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion;

        if (!string.IsNullOrEmpty(infoVersion))
        {
            // Trim the auto-appended git commit hash (after '+') to first 5 chars
            var plusIdx = infoVersion.IndexOf('+');
            if (plusIdx >= 0)
            {
                var baseVer = infoVersion[..plusIdx];
                var shortHash = infoVersion[(plusIdx + 1)..];
                if (shortHash.Length > 5) shortHash = shortHash[..5];
                return $"v{baseVer}+{shortHash}";
            }
            return $"v{infoVersion}";
        }

        var version = assembly.GetName().Version;
        return version is not null ? $"v{version.Major}.{version.Minor}.{version.Build}" : "vunknown";
    }
}
