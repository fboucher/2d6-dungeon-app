using System.Text;
using System.Text.Json;
using c5m._2d6Dungeon.UI.Components.Pages;
using c5m._2d6Dungeon.UI.Components.Shared;
using c5m._2d6Dungeon.UI.Files;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace c5m._2d6Dungeon.UI.Tests;

/// <summary>
/// Export and import of saves on Settings and on both pickers: what the player is told, what reaches the
/// device, and that a second click while one is running does nothing.
/// </summary>
public class SaveTransferTests
{
    private const string ExportAll = "Export all saves to a file";
    private const string ImportTitle = "Import saves from a file";

    private static void AddSaves(FakeD6Service data)
    {
        data.AdventurerRows.Add(new AdventurerDTO { id = 3, name = "Hero 3", level = 1, xp = 0 });
        data.AdventureRows.Add(new AdventureDTO
        {
            id = 7, name = "Crypt", adventurer_id = 3, level = 1, last_saved_datetime = "2026-01-01 10:00:00",
        });
    }

    /// <summary>A real file, made by the exporter from the fake saves.</summary>
    private static async Task<byte[]> SaveFile()
    {
        var data = new FakeD6Service();
        AddSaves(data);
        return (await SaveExporter.ExportAllAsync(data)).Bytes;
    }

    private static async Task<ComponentHost<Settings>> SettingsPage()
    {
        var page = new ComponentHost<Settings>();
        await page.Render();
        return page;
    }

    [Fact]
    public async Task Export_all_hands_the_backup_to_the_device_and_says_what_it_holds()
    {
        await using var page = await SettingsPage();
        AddSaves(page.Data);

        await page.Click(ExportAll);

        var saved = Assert.Single(page.Files.Saved);
        Assert.Equal("application/json", saved.ContentType);
        Assert.StartsWith("2d6-dungeon-backup-", saved.FileName);
        using var json = JsonDocument.Parse(saved.Bytes);
        Assert.Equal("2d6-dungeon-save", json.RootElement.GetProperty("format").GetString());
        Assert.Equal(1, json.RootElement.GetProperty("adventurers").GetArrayLength());
        Assert.Contains($"Exported 1 adventurer and 1 adventure to {saved.FileName}.", await page.Markup());
    }

    [Fact]
    public async Task A_save_dialog_that_fails_shows_its_reason_as_it_is()
    {
        await using var page = await SettingsPage();
        AddSaves(page.Data);
        page.Files.SaveResult = FileSaveResult.Failed("There is no room left on the device.");

        await page.Click(ExportAll);

        var markup = await page.Markup();
        Assert.Contains("There is no room left on the device.", markup);
        Assert.DoesNotContain("Exported", markup);
    }

    [Fact]
    public async Task A_cancelled_save_dialog_says_nothing()
    {
        await using var page = await SettingsPage();
        AddSaves(page.Data);
        page.Files.SaveResult = FileSaveResult.Cancelled();

        await page.Click(ExportAll);

        var markup = await page.Markup();
        Assert.DoesNotContain("Exported", markup);
        Assert.DoesNotContain("could not", markup);
    }

    [Fact]
    public async Task An_export_that_cannot_be_built_shows_the_message_of_the_exporter()
    {
        await using var page = await SettingsPage();

        await page.Click(ExportAll);

        Assert.Empty(page.Files.Saved);
        Assert.Contains("There are no saves to export.", await page.Markup());
    }

    [Fact]
    public async Task Import_creates_the_saves_and_warns_that_a_second_import_duplicates_them()
    {
        await using var page = await SettingsPage();
        page.Files.Next = FakeFileExchange.File("saves.json", await SaveFile());

        await page.Click(ImportTitle);

        var bundle = Assert.Single(page.Importer.Bundles);
        Assert.Single(bundle.Adventurers);
        Assert.Single(bundle.Adventures);
        var markup = await page.Markup();
        Assert.Contains("Imported 1 adventurer and 1 adventure.", markup);
        Assert.Contains("Importing the same file again creates duplicates.", markup);
    }

    [Fact]
    public async Task A_file_the_reader_rejects_shows_its_message_and_imports_nothing()
    {
        await using var page = await SettingsPage();
        page.Files.Next = FakeFileExchange.File("notes.json", Encoding.UTF8.GetBytes("not json at all"));
        var expected = Assert.Throws<SaveFileException>(() => SaveBundleReader.Read("not json at all"u8.ToArray())).Message;

        await page.Click(ImportTitle);

        Assert.Empty(page.Importer.Bundles);
        Assert.EndsWith("Nothing was imported.", expected);
        Assert.Contains(expected, await page.Markup());
    }

    [Fact]
    public async Task A_failed_import_shows_the_error_and_the_rows_left_behind()
    {
        await using var page = await SettingsPage();
        page.Files.Next = FakeFileExchange.File("saves.json", await SaveFile());
        page.Importer.Result = SaveImportResult.Failure(
            "The data service did not answer. Nothing was imported.", ["adventurer 12", "adventure 5"]);

        await page.Click(ImportTitle);

        var markup = await page.Markup();
        Assert.Contains("The data service did not answer. Nothing was imported.", markup);
        Assert.Contains("adventurer 12, adventure 5", markup);
        Assert.DoesNotContain("Imported", markup);
    }

    [Fact]
    public async Task A_cancelled_file_chooser_changes_nothing()
    {
        await using var page = await SettingsPage();
        page.Files.Next = null;

        await page.Click(ImportTitle);

        Assert.Equal(1, page.Files.Picks);
        Assert.Empty(page.Importer.Bundles);
    }

    [Fact]
    public async Task A_second_click_during_an_import_does_nothing()
    {
        await using var page = await SettingsPage();
        page.Files.Next = FakeFileExchange.File("saves.json", await SaveFile());
        var gate = page.Importer.Hold();

        var first = page.Click(ImportTitle);
        await page.Click(ImportTitle);
        gate.SetResult();
        await first;

        Assert.Single(page.Importer.Bundles);
        Assert.Equal(1, page.Files.Picks);
    }

    [Fact]
    public async Task The_browser_gets_a_real_file_input_and_a_device_gets_a_button()
    {
        await using var browser = new ComponentHost<Settings>();
        browser.Files.CanPickFromCode = false;
        await browser.Render();
        await using var device = await SettingsPage();

        Assert.Single(await browser.Components<InputFile>());
        Assert.Empty(await device.Components<InputFile>());
        Assert.False(await browser.HasButton(ImportTitle));
        Assert.True(await device.HasButton(ImportTitle));
    }

    [Fact]
    public async Task A_file_chosen_in_the_browser_is_imported_and_the_input_is_renewed_for_the_next_one()
    {
        await using var page = new ComponentHost<Settings>();
        page.Files.CanPickFromCode = false;
        await page.Render();
        var before = Assert.Single(await page.Components<InputFile>());

        var file = new MemoryBrowserFile("saves.json", await SaveFile());
        await page.Invoke(() => before.OnChange.InvokeAsync(new InputFileChangeEventArgs([file])));

        Assert.Single(page.Importer.Bundles);
        Assert.Contains("Imported 1 adventurer and 1 adventure.", await page.Markup());
        Assert.NotSame(before, Assert.Single(await page.Components<InputFile>()));
    }

    [Theory]
    [InlineData(SaveBundleReader.MaxFileBytes + 1L)]
    [InlineData(21L * 1024 * 1024)]
    [InlineData(30L * 1024 * 1024)]
    public async Task A_browser_file_over_the_limit_gets_the_message_of_the_reader_not_that_of_blazor(long size)
    {
        await using var page = new ComponentHost<Settings>();
        page.Files.CanPickFromCode = false;
        await page.Render();
        var input = Assert.Single(await page.Components<InputFile>());

        var file = new SizedBrowserFile("big.json", size);
        await page.Invoke(() => input.OnChange.InvokeAsync(new InputFileChangeEventArgs([file])));

        var markup = await page.Markup();
        Assert.Contains("The file is larger than 20 MB, so it is not a 2d6 Dungeon save file. Nothing was imported.", markup);
        Assert.DoesNotContain("exceeds the maximum", markup);
        Assert.Empty(page.Importer.Bundles);
        Assert.False(file.WasOpened);
    }

    [Fact]
    public async Task A_browser_file_of_exactly_the_limit_is_still_imported()
    {
        await using var page = new ComponentHost<Settings>();
        page.Files.CanPickFromCode = false;
        await page.Render();
        var input = Assert.Single(await page.Components<InputFile>());

        // A real save, padded with white space (which JSON ignores) to exactly 20 MB.
        var save = await SaveFile();
        var bytes = new byte[SaveBundleReader.MaxFileBytes];
        Array.Fill(bytes, (byte)' ');
        save.CopyTo(bytes, 0);
        var file = new SizedBrowserFile("limit.json", bytes.Length, bytes);
        await page.Invoke(() => input.OnChange.InvokeAsync(new InputFileChangeEventArgs([file])));

        Assert.Single(page.Importer.Bundles);
        Assert.Contains("Imported 1 adventurer and 1 adventure.", await page.Markup());
    }

    [Fact]
    public async Task The_adventure_picker_exports_the_adventure_of_its_row_and_loads_the_list_after_an_import()
    {
        await using var page = new ComponentHost<AdventurePicker>();
        AddSaves(page.Data);
        await page.Render();
        var loads = page.Data.AdventurePreviewLoads;

        await page.Click("Export adventure Crypt with its adventurer to a file");

        var saved = Assert.Single(page.Files.Saved);
        Assert.StartsWith("2d6-dungeon-adventure-crypt-", saved.FileName);
        using (var json = JsonDocument.Parse(saved.Bytes))
        {
            Assert.Equal(1, json.RootElement.GetProperty("adventures").GetArrayLength());
            Assert.Equal(1, json.RootElement.GetProperty("adventurers").GetArrayLength());
        }

        page.Files.Next = FakeFileExchange.File("saves.json", await SaveFile());
        await page.Click(ImportTitle);

        Assert.True(page.Data.AdventurePreviewLoads > loads + 1, "the list is loaded again after the import");
    }

    [Fact]
    public async Task The_adventurer_picker_exports_the_adventurer_of_its_row()
    {
        await using var page = new ComponentHost<AdventurerPicker>();
        AddSaves(page.Data);
        await page.Render();

        await page.Click("Export adventurer Hero 3 to a file");

        var saved = Assert.Single(page.Files.Saved);
        Assert.StartsWith("2d6-dungeon-adventurer-hero-3-", saved.FileName);
        using var json = JsonDocument.Parse(saved.Bytes);
        Assert.Equal(0, json.RootElement.GetProperty("adventures").GetArrayLength());
    }

    [Fact]
    public async Task A_row_export_does_not_open_the_row()
    {
        await using var page = new ComponentHost<AdventurePicker>();
        AddSaves(page.Data);
        await page.Render();

        Assert.True(await page.StopsClicks("save-transfer"));
    }

    // The browser as a host: a save is a download of a stream, and a refused download is a message.
    [Fact]
    public async Task The_browser_exchange_downloads_through_a_stream_reference()
    {
        var scripts = new FakeScripts();
        var exchange = new BrowserFileExchange(scripts);

        var result = await exchange.SaveAsync("saves.json", "application/json", [1, 2, 3]);

        Assert.Equal(FileSaveOutcome.Saved, result.Outcome);
        Assert.False(exchange.CanPickFromCode);
        var download = Assert.Single(scripts.Calls, call => call.Identifier == "download");
        Assert.Equal("saves.json", download.Args[0]);
        Assert.Equal("application/json", download.Args[1]);
        Assert.IsType<DotNetStreamReference>(download.Args[2]);
        await Assert.ThrowsAsync<NotSupportedException>(() => exchange.PickAsync());
    }

    [Fact]
    public async Task A_download_the_browser_cannot_make_is_a_failed_save()
    {
        var exchange = new BrowserFileExchange(new FakeScripts { Disconnected = true });

        var result = await exchange.SaveAsync("saves.json", "application/json", [1]);

        Assert.Equal(FileSaveOutcome.Failed, result.Outcome);
        Assert.Contains("could not download", result.Reason);
    }

    [Fact]
    public void The_browser_exchange_is_registered_for_each_circuit()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IJSRuntime>(new FakeScripts());
        services.AddBrowserFileExchange();

        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        Assert.IsType<BrowserFileExchange>(scope.ServiceProvider.GetRequiredService<IFileExchange>());
    }

    private sealed class MemoryBrowserFile(string name, byte[] bytes) : IBrowserFile
    {
        public string Name => name;
        public DateTimeOffset LastModified => DateTimeOffset.UnixEpoch;
        public long Size => bytes.Length;
        public string ContentType => "application/json";

        public Stream OpenReadStream(long maxAllowedSize = 512000, CancellationToken cancellationToken = default) =>
            new MemoryStream(bytes);
    }

    /// <summary>Like Blazor's file: it refuses to open more than the size it is given, with Blazor's own message.</summary>
    private sealed class SizedBrowserFile(string name, long size, byte[]? bytes = null) : IBrowserFile
    {
        public bool WasOpened { get; private set; }
        public string Name => name;
        public DateTimeOffset LastModified => DateTimeOffset.UnixEpoch;
        public long Size => size;
        public string ContentType => "application/json";

        public Stream OpenReadStream(long maxAllowedSize = 512000, CancellationToken cancellationToken = default)
        {
            WasOpened = true;
            if (size > maxAllowedSize)
            {
                throw new IOException($"Supplied file with size {size} bytes exceeds the maximum of {maxAllowedSize} bytes.");
            }

            return new MemoryStream(bytes ?? new byte[size]);
        }
    }
}
