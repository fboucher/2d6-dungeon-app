namespace c5m._2d6Dungeon.UI.Components.Shared;

/// <summary>What an export or import has to tell the player: lines of text, shown as they are.</summary>
public sealed record TransferNotice(bool IsError, IReadOnlyList<string> Lines)
{
    public static TransferNotice Info(params string[] lines) => new(false, lines);

    public static TransferNotice Error(params string[] lines) => new(true, lines);
}
