using c5m._2d6Dungeon;
using Microsoft.Extensions.Logging.Abstractions;

namespace _2d6_dungeon_service.Tests;

/// <summary>The content shipped from database/scripts/2-data.sql, and the offline provider's queries on it.</summary>
public class GameContentTests
{
    private static IReadOnlyList<ContentRow> Rows(string table) =>
        SqlContentReader.Read(GameContent.ReadEmbeddedSql())[table].Rows;

    // Content queries never open the save database
    private static SqliteD6Service Service() =>
        new(new SaveDatabase("Data Source=unused;Mode=Memory;Cache=Shared"), NullLogger<SqliteD6Service>.Instance);

    [Fact]
    public void EveryTable_ParsesAndIsNotEmpty()
    {
        var tables = SqlContentReader.Read(GameContent.ReadEmbeddedSql());

        Assert.Equal(8, tables.Count);
        Assert.All(tables.Values, table => Assert.True(table.Rows.Count > 0, $"{table.Definition.Name} is empty."));
    }

    [Fact]
    public void EveryRoomSizeAndRoll_IsUnique()
    {
        var duplicates = Rows("rooms")
            .GroupBy(room => (Size: room.Text("size")!.ToLowerInvariant(), Roll: room.Integer("roll")))
            .Where(group => group.Count() > 1)
            .Select(group => group.Key);

        Assert.Empty(duplicates);
    }

    [Fact]
    public void MetaTableCodes_AndCsvTables_MatchOneToOne()
    {
        var codes = Rows("meta_table").Select(row => row.Text("code")!).Order(StringComparer.Ordinal);

        Assert.Equal(GameTables.GetTableCodes(), codes);
    }

    [Fact]
    public void EveryManoeuvre_BelongsToAWeapon()
    {
        var weapons = Rows("weapons").Select(row => (int?)row.Id).ToHashSet();

        Assert.All(Rows("weapon_manoeuvres"), row => Assert.Contains(row.Integer("weapon_id"), weapons));
    }

    [Fact]
    public async Task EveryContentQuery_ReturnsEveryRowOrderedById()
    {
        var service = Service();

        Assert.Equal(Rows("creatures").Select(r => r.Id), (await service.GetCreatures()).Select(c => c.id));
        Assert.Equal(Rows("weapons").Select(r => r.Id), (await service.GetWeapons()).value!.Select(w => w.Id));
        Assert.Equal(Rows("armour_pieces").Select(r => r.Id), (await service.GetArmourPieces()).value.Select(a => a.Id));
        Assert.Equal(Rows("magic_scrolls").Select(r => r.Id), (await service.GetMagicScrolls()).value.Select(s => s.Id));
        Assert.Equal(Rows("magic_potions").Select(r => r.Id), (await service.GetMagicPotions()).Select(p => p.Id));
        Assert.Equal(Rows("meta_table").Select(r => r.Id), (await service.GetMetaTables()).Value.Select(t => t.Id));
    }

    [Fact]
    public async Task InitialEquipment_IsWhatTheContentMarksAsInitial()
    {
        var service = Service();

        var armour = (await service.GetInitialArmourPieces()).value;
        var scrolls = (await service.GetInitialMagicScrolls()).value;

        Assert.NotEmpty(armour);
        Assert.NotEmpty(scrolls);
        Assert.Equal(Rows("armour_pieces").Where(r => r.Boolean("is_initial") == true).Select(r => r.Id), armour.Select(a => a.Id));
        Assert.Equal(Rows("magic_scrolls").Where(r => r.Boolean("is_initial") == true).Select(r => r.Id), scrolls.Select(s => s.Id));
        Assert.All(scrolls, s => Assert.True(s.IsInitial));
    }

    [Fact]
    public async Task ContentObjects_CarryTheStoredValues()
    {
        var service = Service();

        var armour = (await service.GetArmourPieces()).value.Single(a => a.Name == "Bishop's Mantle");
        var creature = (await service.GetCreatures()).Single(c => c.name == "APOTHECARY");
        var scroll = (await service.GetMagicScrolls()).value.Single(s => s.ScrollType == "FIREBALL");
        var potion = await service.GetInitialMagicPotion();
        var weapon = (await service.GetWeapons()).value!.Single(w => w.Id == 2);
        var meta = (await service.GetMetaTables()).Value.Single(t => t.Code == "ext2");

        Assert.Equal(("1-2", "-1 Damage"), (armour.DiceSet, armour.Modifier));
        Assert.Equal((1, "Humanoid", 12, 35, 1, "Roll on POT1"), (creature.level, creature.creature_type,
            creature.health_points, creature.experience, creature.shift_points, creature.treasure));
        Assert.Equal("4-5|FIRE BOMB|D6 -2 damage", creature.manoeuvre1);
        Assert.Equal(("INSTANT", "PRIMORDIAL", "4-4", "20gs", "-1", "CAUSES 20 DAMAGE"),
            (scroll.Duration, scroll.Orbit, scroll.DispelDoubles, scroll.Cost, scroll.Fail, scroll.Modifier));
        Assert.Equal(("HEALING", 10, "18gs"), (potion.PotionType, potion.HealAmount, potion.Cost));
        Assert.Equal("GREATAXE", weapon.Name);
        Assert.Equal(("Exit Type Table 2", 2), (meta.Name, meta.Level));
    }

    [Theory]
    [InlineData(1, 1, 10)]
    [InlineData(1, 2, 8)]
    [InlineData(1, 3, 6)]
    [InlineData(2, 1, 10)]
    [InlineData(2, 2, 8)]
    [InlineData(2, 3, 6)]
    [InlineData(3, 1, 10)]
    [InlineData(3, 2, 8)]
    [InlineData(3, 3, 6)]
    public async Task ManoeuvreList_IsFilteredByWeaponAndLevel(int weaponId, int level, int expectedCount)
    {
        var list = (await Service().GetWeaponManoeuvreList(weaponId, level))!.value;

        Assert.Equal(expectedCount, list.Count);
        Assert.All(list, m => Assert.Equal((weaponId, level), (m.WeaponId, m.Level)));
        Assert.All(list, m => Assert.NotNull(m.DiceSet));
        Assert.Equal(Rows("weapon_manoeuvres")
            .Where(r => r.Integer("weapon_id") == weaponId && r.Integer("level") == level).Select(r => r.Id),
            list.Select(m => m.Id));
    }

    [Fact]
    public async Task ManoeuvreList_WithNoMatch_IsEmpty()
    {
        Assert.Empty((await Service().GetWeaponManoeuvreList(99, 1))!.value);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task InitialWeaponManoeuvres_ReturnsOnlyTheThreeStarterRows(int weaponId)
    {
        var list = (await Service().GetInitialWeaponManoeuvres(weaponId))!.value;

        Assert.Equal(3, list.Count);
        Assert.All(list, m => Assert.Equal((weaponId, 1, true), (m.WeaponId, m.Level, m.IsInitial)));
        Assert.Equal(new[] { "1-2", "5-2", "3-2" }, list.Select(m => m.DiceSet));
    }

    [Fact]
    public async Task RollRoom_FindsEveryRoomByRollAndSize_IgnoringCase()
    {
        var service = Service();

        foreach (var row in Rows("rooms"))
        {
            var room = await service.RollRoom(row.Integer("roll")!.Value, row.Text("size")!.ToUpperInvariant());

            Assert.Equal(row.Id, room.id);
            Assert.Equal(row.Integer("roll"), room.roll);
            Assert.Equal(row.Integer("level"), room.level);
            Assert.Equal(row.Text("room_type"), room.room_type);
            Assert.Equal(row.Text("description"), room.description);
            Assert.Equal(row.Text("encounter"), room.encounter);
            Assert.Equal(row.Text("exits"), room.exits);
            Assert.Equal(row.Boolean("is_unique"), room.is_unique);
        }
    }

    [Fact]
    public async Task ASmallRoom_HasNoEncounter_AsInTheWebApp()
    {
        Assert.Null((await Service().RollRoom(2, "small")).encounter);
    }

    [Theory]
    [InlineData(99, "small")]
    [InlineData(2, "huge")]
    [InlineData(2, "small' or '1' eq '1")]
    public async Task RollRoom_WithNoMatch_ThrowsInvalidOperationException(int roll, string size)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service().RollRoom(roll, size));
    }

    [Fact]
    public void TextComparisons_IgnoreCase()
    {
        var content = new GameContent(SqlContentReader.Read(
            "INSERT INTO db2d6.magic_potions(potion_type, modifier) VALUES ('healing', 'x');" +
            "INSERT INTO db2d6.rooms(roll, size) VALUES (2, 'Small');"));

        Assert.Equal(1, content.GetInitialMagicPotion().Id);
        Assert.Equal(1, content.RollRoom(2, "small").id);
    }

    [Fact]
    public async Task EveryCall_ReturnsNewObjects()
    {
        var service = Service();

        var creature = (await service.GetCreatures()).First();
        var health = creature.health_points;
        creature.health_points = -100;
        var armour = await service.GetArmourPieces();
        armour.value[0].Name = "changed";
        armour.value.Clear();
        var room = await service.RollRoom(2, "small");
        room.description = "changed";
        var potion = await service.GetInitialMagicPotion();
        potion.Modifier = "changed";

        var again = (await service.GetCreatures()).First();
        Assert.NotSame(creature, again);
        Assert.Equal(health, again.health_points);
        Assert.NotEqual("changed", (await service.GetArmourPieces()).value[0].Name);
        Assert.NotEqual("changed", (await service.RollRoom(2, "small")).description);
        Assert.NotEqual("changed", (await service.GetInitialMagicPotion()).Modifier);
    }

    [Fact]
    public async Task TableData_ComesFromTheTablesInCore()
    {
        var service = Service();

        foreach (var table in (await service.GetMetaTables()).Value)
        {
            Assert.NotEmpty((await service.GetTableData(table.Code))!.Rows);
        }

        Assert.Null(await service.GetTableData("does-not-exist"));
    }
}
