using c5m._2d6Dungeon.UI.Files;

namespace c5m._2d6Dungeon.UI.Tests;

/// <summary>The device side of saving and importing: records what was saved, and hands out the file to import.</summary>
internal sealed class FakeFileExchange : IFileExchange
{
    public bool CanPickFromCode { get; set; } = true;

    public List<(string FileName, string ContentType, byte[] Bytes)> Saved { get; } = [];

    public FileSaveResult SaveResult { get; set; } = FileSaveResult.Saved();

    /// <summary>What the player chooses next; null stands for a cancelled dialog.</summary>
    public PickedFile? Next { get; set; }

    public int Picks { get; private set; }

    public Task<FileSaveResult> SaveAsync(string fileName, string contentType, byte[] bytes)
    {
        Saved.Add((fileName, contentType, bytes));
        return Task.FromResult(SaveResult);
    }

    public Task<PickedFile?> PickAsync()
    {
        Picks++;
        return Task.FromResult(Next);
    }

    public static PickedFile File(string name, byte[] bytes) =>
        new(name, bytes.Length, _ => Task.FromResult<Stream>(new MemoryStream(bytes)));
}

/// <summary>The storage side of an import: records the bundles; a call can be held back.</summary>
internal sealed class FakeSaveImporter : ISaveImporter
{
    private TaskCompletionSource? gate;

    public List<SaveBundle> Bundles { get; } = [];

    public SaveImportResult? Result { get; set; }

    /// <summary>Holds back the next import until the returned source completes.</summary>
    public TaskCompletionSource Hold() => gate = new TaskCompletionSource();

    public async Task<SaveImportResult> ImportAsync(SaveBundle bundle)
    {
        Bundles.Add(bundle);

        if (gate is { } wait)
        {
            gate = null;
            await wait.Task;
        }

        return Result ?? SaveImportResult.Success(
            bundle.Adventurers.Select((_, index) => 100 + index).ToList(),
            bundle.Adventures.Select((_, index) => 200 + index).ToList());
    }
}
