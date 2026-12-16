namespace c5m._2d6Dungeon.UI;

/// <summary>What the shared layouts need to know about the app hosting them.</summary>
/// <param name="Version">The host's version as shown in the footer; see <see cref="AppVersion.From"/>.</param>
public sealed record HostInfo(string Version);
