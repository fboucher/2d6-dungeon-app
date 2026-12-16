namespace c5m._2d6Dungeon.UI.Files;

/// <summary>A file the player chose to import. The stream is opened only when the content is read.</summary>
public sealed class PickedFile
{
    private readonly Func<CancellationToken, Task<Stream>> open;

    public PickedFile(string name, long length, Func<CancellationToken, Task<Stream>> open)
    {
        Name = name;
        Length = length;
        this.open = open;
    }

    public string Name { get; }

    /// <summary>Size in bytes, as the host reports it.</summary>
    public long Length { get; }

    /// <summary>Opens the content for reading. The caller disposes the stream.</summary>
    public Task<Stream> OpenReadAsync(CancellationToken cancellationToken = default) => open(cancellationToken);
}
