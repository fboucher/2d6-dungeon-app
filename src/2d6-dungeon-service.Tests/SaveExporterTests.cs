using System.Text.Json.Nodes;
using c5m._2d6Dungeon;
using c5m._2d6Dungeon.Game;
using static _2d6_dungeon_service.Tests.SaveFileKit;

namespace _2d6_dungeon_service.Tests;

public class SaveExporterSqliteInMemoryTests : SaveExporterTests
{
    internal override ImportTarget NewTarget() => new SqliteTarget(SaveStore.InMemory());
}

public class SaveExporterSqliteTempFileTests : SaveExporterTests
{
    internal override ImportTarget NewTarget() => new SqliteTarget(SaveStore.TempFile());
}

public class SaveExporterHttpTests : SaveExporterTests
{
    internal override ImportTarget NewTarget() => new HttpTarget();

    [Fact]
    public async Task EveryPageOfASaveList_IsExported()
    {
        var api = ((HttpTarget)Target).Api;
        api.PageSize = 1;
        for (var i = 1; i <= 3; i++)
            await SeedLinked($"Hero {i}", $"Game {i}");

        var file = await SaveExporter.ExportAllAsync(Target.Service);

        Assert.Equal(3, file.AdventurerCount);
        Assert.Equal(3, file.AdventureCount);
    }
}

/// <summary>What the export file holds, for both providers (#286, design section 1, "Export scopes").</summary>
public abstract class SaveExporterTests : IDisposable
{
    private ImportTarget? target;

    internal abstract ImportTarget NewTarget();

    internal ImportTarget Target => target ??= NewTarget();

    public void Dispose()
    {
        target?.Dispose();
        GC.SuppressFinalize(this);
    }

    internal async Task<(int AdventurerId, int AdventureId)> SeedLinked(string hero, string game, int rations = 3, string date = "2020-01-02 03:04")
    {
        var adventurerId = await Target.Service.AdventurerCreate(Hero(hero));
        var adventure = Game(game, await Target.Service.GetAdventurer(adventurerId));
        adventure.Adventurer.Rations = rations;
        await Target.Service.AdventureSave(adventure);
        Target.SetDate(adventure.Id, date);

        return (adventurerId, adventure.Id);
    }

    private static JsonObject Parse(SaveExportFile file) => JsonNode.Parse(file.Bytes)!.AsObject();

    #region == Scopes =====

    [Fact]
    public async Task OneAdventure_IsExportedWithItsAdventurerOnce_RefsBeingRowIds()
    {
        await SeedLinked("Other", "Other game");
        var (adventurerId, adventureId) = await SeedLinked("Pair", "The pair");

        var file = await SaveExporter.ExportAdventureAsync(Target.Service, adventureId);

        Assert.Equal(1, file.AdventurerCount);
        Assert.Equal(1, file.AdventureCount);
        var root = Parse(file);
        Assert.Equal("2d6-dungeon-save", (string)root["format"]!);
        Assert.Equal(1, (int)root["formatVersion"]!);
        var adventurer = root["adventurers"]!.AsArray().Single()!;
        Assert.Equal(adventurerId, (int)adventurer["ref"]!);
        Assert.Equal("Pair", (string)adventurer["name"]!);
        var adventure = root["adventures"]!.AsArray().Single()!;
        Assert.Equal(adventurerId, (int)adventure["adventurerRef"]!);
        Assert.Equal("The pair", (string)adventure["name"]!);
        Assert.Equal("2020-01-02 03:04", (string)adventure["last_saved_datetime"]!);
        Assert.Equal(1, (int)adventure["level"]!);
    }

    [Fact]
    public async Task OneAdventurer_IsExportedAlone_WithAnEmptyAdventuresList()
    {
        await SeedLinked("Other", "Other game");
        var lone = await Target.Service.AdventurerCreate(Hero("Lone"));

        var file = await SaveExporter.ExportAdventurerAsync(Target.Service, lone);

        Assert.Equal(1, file.AdventurerCount);
        Assert.Equal(0, file.AdventureCount);
        var root = Parse(file);
        Assert.Equal("Lone", (string)root["adventurers"]![0]!["name"]!);
        Assert.Empty(root["adventures"]!.AsArray());
    }

    [Fact]
    public async Task All_HoldsEveryAdventurerOnce_AndEveryAdventure()
    {
        var (shared, firstGame) = await SeedLinked("Shared", "First");
        var second = Game("Second", await Target.Service.GetAdventurer(shared));
        await Target.Service.AdventureSave(second);
        var lone = await Target.Service.AdventurerCreate(Hero("Lone"));
        var unlinked = Target.Add(new AdventureDTO { name = "Unlinked", adventurer_id = 0, level = 1, last_saved_datetime = "2019-05-05 05:05", serialiazedObj = SaveCodec.Encode(Game("Unlinked", Hero("Embedded only"))) });

        var file = await SaveExporter.ExportAllAsync(Target.Service);

        Assert.Equal(2, file.AdventurerCount);
        Assert.Equal(3, file.AdventureCount);
        var root = Parse(file);
        Assert.Equal(new[] { shared, lone }, root["adventurers"]!.AsArray().Select(a => (int)a!["ref"]!).OrderBy(x => x));
        var refsByName = root["adventures"]!.AsArray().ToDictionary(a => (string)a!["name"]!, a => (int)a!["adventurerRef"]!);
        Assert.Equal(shared, refsByName["First"]);
        Assert.Equal(shared, refsByName["Second"]);
        Assert.Equal(0, refsByName["Unlinked"]);
        Assert.NotEqual(0, firstGame + unlinked); // the rows exist
    }

    [Fact]
    public async Task AnAdventureWhoseAdventurerRowIsMissing_IsExportedWithRefZero_AndItsEmbeddedAdventurer()
    {
        var adventureId = Target.Add(new AdventureDTO { name = "Orphan", adventurer_id = 99, level = 1, last_saved_datetime = "2019-05-05 05:05", serialiazedObj = SaveCodec.Encode(Game("Orphan", Hero("Embedded hero"))) });

        var file = await SaveExporter.ExportAdventureAsync(Target.Service, adventureId);

        Assert.Equal(0, file.AdventurerCount);
        var root = Parse(file);
        Assert.Empty(root["adventurers"]!.AsArray());
        Assert.Equal(0, (int)root["adventures"]![0]!["adventurerRef"]!);
        var blob = SaveCodec.DecodeAdventure((string)root["adventures"]![0]!["serialiazedObj"]!);
        Assert.Equal("Embedded hero", blob.Adventurer.Name);
    }

    [Fact]
    public async Task AnAdventureWithAdventurerZero_IsExportedWithRefZero()
    {
        var adventureId = Target.Add(new AdventureDTO { name = "Unlinked", adventurer_id = 0, level = 1, last_saved_datetime = "x", serialiazedObj = SaveCodec.Encode(Game("Unlinked")) });

        var file = await SaveExporter.ExportAdventureAsync(Target.Service, adventureId);

        Assert.Equal(0, file.AdventurerCount);
        Assert.Equal(0, (int)Parse(file)["adventures"]![0]!["adventurerRef"]!);
    }

    [Fact]
    public async Task EveryExport_IsAFileTheReaderAccepts_WithTheSameCounts()
    {
        var (adventurerId, adventureId) = await SeedLinked("Round", "Trip");

        foreach (var file in new[]
                 {
                     await SaveExporter.ExportAdventureAsync(Target.Service, adventureId),
                     await SaveExporter.ExportAdventurerAsync(Target.Service, adventurerId),
                     await SaveExporter.ExportAllAsync(Target.Service)
                 })
        {
            var bundle = SaveBundleReader.Read(file.Bytes);
            Assert.Equal(file.AdventurerCount, bundle.Adventurers.Count);
            Assert.Equal(file.AdventureCount, bundle.Adventures.Count);
        }
    }

    #endregion

    #region == Content =====

    [Fact]
    public async Task TheFile_IsUtf8WithoutAByteOrderMark_AndKeepsUnicodeNames()
    {
        var (_, adventureId) = await SeedLinked("Éloïse 日本語 🐉 \"quoted\" \\ /", "Quête 🐉");

        var file = await SaveExporter.ExportAdventureAsync(Target.Service, adventureId);

        Assert.Equal((byte)'{', file.Bytes[0]);
        var bundle = SaveBundleReader.Read(file.Bytes);
        Assert.Equal("Éloïse 日本語 🐉 \"quoted\" \\ /", bundle.Adventurers[0].Character.Name);
        Assert.Equal("Quête 🐉", bundle.Adventures[0].Game.Name);
    }

    [Fact]
    public async Task AnAdventureKeepsZeroRations_AStandaloneAdventurerIsExportedAsLoaded_WithThree()
    {
        var (adventurerId, adventureId) = await SeedLinked("Hungry", "Starving", rations: 0);
        // The row of an adventurer that was stored with 0 rations, as a web save can be
        var stored = await Target.Service.GetAdventurer(adventurerId);
        stored.Rations = 0;
        await Target.Service.SaveAdventurer(stored);

        var adventureFile = await SaveExporter.ExportAdventureAsync(Target.Service, adventureId);
        var adventurerFile = await SaveExporter.ExportAdventurerAsync(Target.Service, adventurerId);

        Assert.Equal(0, SaveBundleReader.Read(adventureFile.Bytes).Adventures[0].Game.Adventurer.Rations);
        Assert.Equal(3, SaveBundleReader.Read(adventurerFile.Bytes).Adventurers[0].Character.Rations);
    }

    [Fact]
    public async Task AWebBlobWithANullWeapon_IsExportedAsItIs_WhenItsAdventurerIsMissing()
    {
        var lostBlob = SaveSamples.Fixture("adventure-v1-lost-weapon.txt");
        var adventureId = Target.Add(new AdventureDTO { name = "Lost", adventurer_id = 0, level = 1, last_saved_datetime = "x", serialiazedObj = lostBlob });

        var file = await SaveExporter.ExportAdventureAsync(Target.Service, adventureId);

        var game = SaveCodec.DecodeAdventure((string)Parse(file)["adventures"]![0]!["serialiazedObj"]!);
        Assert.Null(game.Adventurer.Weapon);
        Assert.Equal(0, game.Adventurer.Rations);
    }

    [Fact]
    public async Task AnEmptySavedDate_IsExportedAsEmpty_AndAFileNameKeepsOnlyASlug()
    {
        var (_, adventureId) = await SeedLinked("Dated", "../../Evil Name: * ? \\ é", date: "");

        var file = await SaveExporter.ExportAdventureAsync(Target.Service, adventureId);

        Assert.Equal(string.Empty, (string)Parse(file)["adventures"]![0]!["last_saved_datetime"]!);
        Assert.Matches(@"^2d6-dungeon-adventure-[a-z0-9]+(-[a-z0-9]+)*-\d{8}-\d{4}\.json$", file.FileName);
        Assert.DoesNotContain("/", file.FileName);
        Assert.DoesNotContain("\\", file.FileName);
        Assert.All(file.FileName, c => Assert.True(c < 128));
    }

    [Fact]
    public async Task FileNames_AreCapped_AndUseTheKindOfTheExport()
    {
        var (adventurerId, adventureId) = await SeedLinked(new string('H', 120), new string('G', 120));

        var adventure = await SaveExporter.ExportAdventureAsync(Target.Service, adventureId);
        var adventurer = await SaveExporter.ExportAdventurerAsync(Target.Service, adventurerId);
        var all = await SaveExporter.ExportAllAsync(Target.Service);

        Assert.Matches(@"^2d6-dungeon-adventure-g{40}-\d{8}-\d{4}\.json$", adventure.FileName);
        Assert.Matches(@"^2d6-dungeon-adventurer-h{40}-\d{8}-\d{4}\.json$", adventurer.FileName);
        Assert.Matches(@"^2d6-dungeon-backup-\d{8}-\d{4}\.json$", all.FileName);
    }

    [Fact]
    public async Task ANameWithoutLettersOrDigits_GivesAFileNameWithoutAnEmptySlug()
    {
        var (_, adventureId) = await SeedLinked("???", "日本語");

        var file = await SaveExporter.ExportAdventureAsync(Target.Service, adventureId);

        Assert.Matches(@"^2d6-dungeon-adventure-\d{8}-\d{4}\.json$", file.FileName);
    }

    [Fact]
    public async Task TheFileName_UsesAsciiDigits_WhateverTheCurrentCulture()
    {
        var (_, adventureId) = await SeedLinked("Culture", "Culture");
        var previous = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("ar-SA");

            var file = await SaveExporter.ExportAdventureAsync(Target.Service, adventureId);

            Assert.Matches(@"^2d6-dungeon-adventure-culture-\d{8}-\d{4}\.json$", file.FileName);
            Assert.Matches("^[\\x00-\\x7F]+$", file.FileName);
            Assert.StartsWith("20", file.FileName.Split('-')[^2]);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }
    }

    #endregion

    #region == Failures =====

    [Fact]
    public async Task ExportAll_WithNoSaves_SaysSo()
    {
        var ex = await Assert.ThrowsAsync<SaveFileException>(() => SaveExporter.ExportAllAsync(Target.Service));

        Assert.Equal("There are no saves to export.", ex.Message);
    }

    [Fact]
    public async Task AnUnknownId_IsReported_WithoutAFile()
    {
        await SeedLinked("A", "B");

        var adventure = await Assert.ThrowsAsync<SaveFileException>(() => SaveExporter.ExportAdventureAsync(Target.Service, 424242));
        var adventurer = await Assert.ThrowsAsync<SaveFileException>(() => SaveExporter.ExportAdventurerAsync(Target.Service, 424242));

        Assert.Equal("There is no adventure with ID 424242, so nothing was exported.", adventure.Message);
        Assert.Equal("There is no adventurer with ID 424242, so nothing was exported.", adventurer.Message);
    }

    [Fact]
    public async Task ExportAll_StopsAtAnUnreadableAdventure_NamingIt_AndWritesNothing()
    {
        await SeedLinked("Fine", "Fine one");
        var broken = Target.Add(new AdventureDTO { name = "Broken", adventurer_id = 0, level = 1, last_saved_datetime = "x", serialiazedObj = SaveSamples.Blob("[1]") });
        await SeedLinked("Fine too", "Fine two");

        var ex = await Assert.ThrowsAsync<SaveFileException>(() => SaveExporter.ExportAllAsync(Target.Service));

        Assert.StartsWith($"Adventure {broken} ('Broken') cannot be read (", ex.Message);
        Assert.EndsWith(" Nothing was exported.", ex.Message);
        Assert.NotNull(ex.InnerException);
    }

    [Fact]
    public async Task ExportAll_StopsAtAnUnreadableAdventurer_NamingIt()
    {
        var broken = Target.Add(new AdventurerDTO { name = "Broken hero", level = 1, serialiazedObj = "%%%" });
        await SeedLinked("Fine", "Fine one");

        var ex = await Assert.ThrowsAsync<SaveFileException>(() => SaveExporter.ExportAllAsync(Target.Service));

        Assert.StartsWith($"Adventurer {broken} ('Broken hero') cannot be read (", ex.Message);
        Assert.EndsWith(" Nothing was exported.", ex.Message);
    }

    [Fact]
    public async Task AnAdventureWithoutItsAdventurerInTheSaveData_CannotBeExported()
    {
        var blob = BlobWith(Game("Hollow"), node => { node["Adventurer"] = null; return node; });
        var id = Target.Add(new AdventureDTO { name = "Hollow", adventurer_id = 0, level = 1, last_saved_datetime = "x", serialiazedObj = blob });

        var ex = await Assert.ThrowsAsync<SaveFileException>(() => SaveExporter.ExportAdventureAsync(Target.Service, id));

        Assert.Equal($"Adventure {id} ('Hollow') cannot be read: its save data is incomplete. Nothing was exported.", ex.Message);
    }

    [Fact]
    public async Task AFailingList_IsReportedAsAnExportFailure_NotAsAnException()
    {
        await SeedLinked("Fine", "Fine one");
        Target.BreakAdventurerList();

        var ex = await Assert.ThrowsAsync<SaveFileException>(() => SaveExporter.ExportAllAsync(Target.Service));

        Assert.StartsWith("The list of adventurers cannot be read (", ex.Message);
        Assert.EndsWith(" Nothing was exported.", ex.Message);
    }

    #endregion
}
