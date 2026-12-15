using c5m._2d6Dungeon;
using c5m._2d6Dungeon.Game;
using static _2d6_dungeon_service.Tests.SaveFileKit;

namespace _2d6_dungeon_service.Tests;

/// <summary>Export from one provider, import into another, and back: the content survives and the kinds of save do not matter (#286).</summary>
public class SaveRoundTripTests
{
    public static IEnumerable<object[]> Pairs()
    {
        var kinds = new[] { "memory", "file", "http" };
        foreach (var from in kinds)
            foreach (var to in kinds)
                yield return new object[] { from, to };
    }

    private static ImportTarget New(string kind) => kind switch
    {
        "memory" => new SqliteTarget(SaveStore.InMemory()),
        "file" => new SqliteTarget(SaveStore.TempFile()),
        _ => new HttpTarget()
    };

    /// <summary>A mixed set: a linked pair, an adventurer on its own, an unlinked web adventure, a lost weapon one and a 0 rations one.</summary>
    private static async Task Populate(ImportTarget source)
    {
        var service = source.Service;
        var hero = await service.AdventurerCreate(Hero("Éloïse 🐉", rations: 0));
        var linked = Game("Linked quest", await service.GetAdventurer(hero));
        linked.Adventurer.Rations = 0;
        linked.Journal = "[2026-01-02 03:04] a line";
        await service.AdventureSave(linked);
        source.SetDate(linked.Id, "2020-02-03 04:05");

        await service.AdventurerCreate(Hero("Lone wolf"));

        source.Add(new AdventureDTO { name = "Fixture adventure", adventurer_id = 0, level = 1, last_saved_datetime = "2019-01-01 01:01", serialiazedObj = SaveSamples.Fixture("adventure-v1.txt") });
        var weaponOwner = source.Add(new AdventurerDTO { name = "Fixture Hero", level = 2, xp = 45, serialiazedObj = SaveSamples.Fixture("adventurer-v1.txt") });
        source.Add(new AdventureDTO { name = "Fixture adventure", adventurer_id = weaponOwner, level = 1, last_saved_datetime = "2018-02-02 02:02", serialiazedObj = SaveSamples.Fixture("adventure-v1-lost-weapon.txt") });
        source.Add(new AdventureDTO { name = "Zero rations adventure", adventurer_id = 0, level = 1, last_saved_datetime = "2017-03-03 03:03", serialiazedObj = SaveSamples.Fixture("adventure-v1-zero-rations.txt") });
    }

    private static async Task<List<string>> Adventurers(ImportTarget target)
    {
        var lines = new List<string>();
        foreach (var preview in (await target.Service.GetAdventurerPreviews())!.value)
            lines.Add(Normalize(await target.Service.GetAdventurer(preview.id)));

        return lines;
    }

    private static async Task<List<string>> Content(ImportTarget target)
    {
        var lines = new List<string>();
        foreach (var preview in (await target.Service.GetAdventurePreviews())!.value)
        {
            var game = await target.Service.GetAdventure(preview.id);
            lines.Add($"adventure {preview.name}|{preview.level}|{preview.last_saved_datetime}|{Normalize(game)}");
        }

        return lines.OrderBy(l => l, StringComparer.Ordinal).ToList();
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public async Task ABackupExportedFromOneProvider_ImportsIntoAnother_WithTheSameContent(string from, string to)
    {
        using var source = New(from);
        using var destination = New(to);
        await Populate(source);

        var file = await SaveExporter.ExportAllAsync(source.Service);
        var result = await destination.Importer.ImportAsync(SaveBundleReader.Read(file.Bytes));

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(await Content(source), await Content(destination));
        var destinationAdventurers = await Adventurers(destination);
        foreach (var adventurer in await Adventurers(source))
            Assert.Contains(adventurer, destinationAdventurers);
        Assert.Equal(source.AdventureCount, destination.AdventureCount);
        // The web unlinked and the 0 rations adventures had no adventurer: each gets one at import
        Assert.Equal(source.AdventurerCount + 2, destination.AdventurerCount);
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public async Task AFileExportedAgainFromTheDestination_HoldsTheSameSaves_AndTheSameBytesApartFromIdsAndNames(string from, string to)
    {
        using var source = New(from);
        using var destination = New(to);
        await Populate(source);
        var first = await SaveExporter.ExportAllAsync(source.Service);
        await destination.Importer.ImportAsync(SaveBundleReader.Read(first.Bytes));

        var second = await SaveExporter.ExportAllAsync(destination.Service);

        var a = SaveBundleReader.Read(first.Bytes);
        var b = SaveBundleReader.Read(second.Bytes);
        Assert.Equal(a.Adventures.Count, b.Adventures.Count);
        Assert.Equal(
            a.Adventures.Select(x => x.LastSavedDateTime + "|" + Normalize(x.Game)).OrderBy(x => x, StringComparer.Ordinal),
            b.Adventures.Select(x => x.LastSavedDateTime + "|" + Normalize(x.Game)).OrderBy(x => x, StringComparer.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public async Task ZeroRationsOfAnAdventure_SurviveTwoRoundsBetweenTheProviders(string from, string to)
    {
        using var source = New(from);
        using var destination = New(to);
        var hero = await source.Service.AdventurerCreate(Hero("Hungry"));
        var game = Game("Starving", await source.Service.GetAdventurer(hero));
        game.Adventurer.Rations = 0;
        await source.Service.AdventureSave(game);

        var current = source;
        foreach (var next in new[] { destination, source, destination })
        {
            var id = (await current.Service.GetAdventurePreviews())!.value.Last().id;
            var file = await SaveExporter.ExportAdventureAsync(current.Service, id);
            var result = await next.Importer.ImportAsync(SaveBundleReader.Read(file.Bytes));
            Assert.True(result.Succeeded, result.Error);
            Assert.Equal(0, (await next.Service.GetAdventure(result.AdventureIds[0])).Adventurer.Rations);
            current = next;
        }
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public async Task AStandaloneAdventurerWithZeroRations_ExportsAndImportsAsThree(string from, string to)
    {
        using var source = New(from);
        using var destination = New(to);
        var hero = await source.Service.AdventurerCreate(Hero("Hungry"));
        var stored = await source.Service.GetAdventurer(hero);
        stored.Rations = 0;
        await source.Service.SaveAdventurer(stored);

        var file = await SaveExporter.ExportAdventurerAsync(source.Service, hero);
        var result = await destination.Importer.ImportAsync(SaveBundleReader.Read(file.Bytes));

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(3, (await destination.Service.GetAdventurer(result.AdventurerIds[0])).Rations);
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public async Task ASingleAdventureWithItsAdventurer_ImportsLinked_WithTheWeaponOfItsAdventurer(string from, string to)
    {
        using var source = New(from);
        using var destination = New(to);
        var owner = source.Add(new AdventurerDTO { name = "Fixture Hero", level = 2, xp = 45, serialiazedObj = SaveSamples.Fixture("adventurer-v1.txt") });
        var lost = source.Add(new AdventureDTO { name = "Lost weapon", adventurer_id = owner, level = 1, last_saved_datetime = "2018-02-02 02:02", serialiazedObj = SaveSamples.Fixture("adventure-v1-lost-weapon.txt") });

        var file = await SaveExporter.ExportAdventureAsync(source.Service, lost);
        var result = await destination.Importer.ImportAsync(SaveBundleReader.Read(file.Bytes));

        Assert.True(result.Succeeded, result.Error);
        Assert.Single(result.AdventurerIds);
        var game = await destination.Service.GetAdventure(result.AdventureIds[0]);
        Assert.Equal("Dagger", game.Adventurer.Weapon!.Name);
        Assert.Equal(result.AdventurerIds[0], game.Adventurer.Id);
        Assert.Equal("2018-02-02 02:02", destination.AdventureRow(result.AdventureIds[0]).last_saved_datetime);
    }
}
