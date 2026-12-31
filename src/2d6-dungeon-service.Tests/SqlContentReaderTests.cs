using c5m._2d6Dungeon;

namespace _2d6_dungeon_service.Tests;

/// <summary>The strict reader of 2-data.sql: what it accepts, what it refuses, and IDs and defaults.</summary>
public class SqlContentReaderTests
{
    private static IReadOnlyList<ContentRow> Rows(string sql, string table) => SqlContentReader.Read(sql)[table].Rows;

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void Read_NumbersRowsInFileOrderAcrossStatements(string newLine)
    {
        var sql = string.Join(newLine,
            "-- potions",
            "INSERT INTO db2d6.magic_potions(potion_type, modifier) VALUES",
            "    ('A', 'one'), -- trailing comment",
            "    ('B', 'two');",
            "INSERT INTO db2d6.meta_table(code, name, level) VALUES ('x', 'X', 1);",
            "INSERT INTO db2d6.magic_potions(modifier, potion_type) VALUES('three', 'C');",
            "--");

        var rows = Rows(sql, "magic_potions");

        Assert.Equal(new[] { 1, 2, 3 }, rows.Select(r => r.Id));
        Assert.Equal(new[] { "A", "B", "C" }, rows.Select(r => r.Text("potion_type")));
        Assert.Equal(1, Assert.Single(Rows(sql, "meta_table")).Id);
    }

    [Fact]
    public void Read_ReturnsEveryTable()
    {
        var tables = SqlContentReader.Read(" \t\r\n-- nothing\r\n");

        Assert.Equal(ContentSchema.Tables.Select(t => t.Name).Order(), tables.Keys.Order());
        Assert.All(tables.Values, table => Assert.Empty(table.Rows));
    }

    [Fact]
    public void Read_UnderstandsEveryLiteral()
    {
        var sql = "INSERT INTO db2d6.magic_scrolls (scroll_type, description, duration, orbit, cost, modifier, is_initial) " +
                  "VALUES ('Bishop''s', 'a \\'b\\' \\\\ \\\"c\\\" -- not a comment; (x, y)', '', NULL, 'two\nlines', 'm', true);" +
                  "INSERT INTO db2d6.rooms(roll, level, is_unique) VALUES(-3,\t12, false);";

        var scroll = Assert.Single(Rows(sql, "magic_scrolls"));
        var room = Assert.Single(Rows(sql, "rooms"));

        Assert.Equal("Bishop's", scroll.Text("scroll_type"));
        Assert.Equal("a 'b' \\ \"c\" -- not a comment; (x, y)", scroll.Text("description"));
        Assert.Equal(string.Empty, scroll.Text("duration"));
        Assert.Null(scroll.Text("orbit"));
        Assert.Equal("two\nlines", scroll.Text("cost"));
        Assert.True(scroll.Boolean("is_initial"));
        Assert.Equal(-3, room.Integer("roll"));
        Assert.Equal(12, room.Integer("level"));
        Assert.False(room.Boolean("is_unique"));
    }

    [Fact]
    public void Read_GivesMissingColumnsTheSchemaDefault_AndKeepsAnExplicitNull()
    {
        var sql = "INSERT INTO db2d6.rooms(roll) VALUES (2);" +
                  "INSERT INTO db2d6.rooms(level, size) VALUES (NULL, 'small');" +
                  "INSERT INTO db2d6.armour_pieces(name) VALUES ('Cap');" +
                  "INSERT INTO db2d6.weapon_manoeuvres(weapon_id) VALUES (1);" +
                  "INSERT INTO db2d6.creatures(name, creature_type) VALUES ('Rat', 'Animal');";

        var rooms = Rows(sql, "rooms");
        Assert.Equal(1, rooms[0].Integer("level"));
        Assert.Null(rooms[0].Text("encounter"));
        Assert.False(rooms[0].Boolean("is_unique"));
        Assert.Null(rooms[1].Integer("level"));
        Assert.Equal(0, rooms[1].Integer("roll"));

        var armour = Assert.Single(Rows(sql, "armour_pieces"));
        Assert.Equal("1", armour.Text("dice_set"));
        Assert.False(armour.Boolean("is_initial"));
        var manoeuvre = Assert.Single(Rows(sql, "weapon_manoeuvres"));
        Assert.Equal("1-1", manoeuvre.Text("dice_set"));
        Assert.False(manoeuvre.Boolean("is_initial"));
        var creature = Assert.Single(Rows(sql, "creatures"));
        Assert.Equal((1, 1, 0, 0), (creature.Integer("level"), creature.Integer("health_points"),
            creature.Integer("experience"), creature.Integer("shift_points")));
    }

    [Fact]
    public void Read_KeepsExplicitWeaponIds_OrderedById()
    {
        var rows = Rows("INSERT INTO db2d6.weapons(id, name) VALUES(7, 'B');INSERT INTO db2d6.weapons(name, id) VALUES('A', 2);", "weapons");

        Assert.Equal(new[] { 2, 7 }, rows.Select(r => r.Id));
        Assert.Equal(new[] { "A", "B" }, rows.Select(r => r.Text("name")));
        Assert.Equal(2, rows[0].Integer("id"));
    }

    private const string Start = "-- line 1\r\nINSERT INTO db2d6.weapons(id, name) VALUES(1, 'ok');\r\n";

    [Theory]
    // Statements other than INSERT
    [InlineData("UPDATE db2d6.weapons SET name = 'x';", 3)]
    [InlineData("DELETE FROM db2d6.weapons;", 3)]
    [InlineData("SET NAMES utf8mb4;", 3)]
    [InlineData("insert INTO db2d6.weapons(id, name) VALUES(2, 'x');", 3)]
    [InlineData("INSERT IGNORE INTO db2d6.weapons(id, name) VALUES(2, 'x');", 3)]
    [InlineData(";", 3)]
    // Other comment styles
    [InlineData("/* block */", 3)]
    [InlineData("# hash", 3)]
    [InlineData("--no space", 3)]
    // Tables and columns
    [InlineData("INSERT INTO weapons(id, name) VALUES(2, 'x');", 3)]
    [InlineData("INSERT INTO db2d6.adventures(name) VALUES('x');", 3)]
    [InlineData("INSERT INTO db2d6.weapons(id, title) VALUES(2, 'x');", 3)]
    [InlineData("INSERT INTO db2d6.weapons(id, name, name) VALUES(2, 'x', 'y');", 3)]
    [InlineData("INSERT INTO db2d6.weapons VALUES(2, 'x');", 3)]
    [InlineData("INSERT INTO db2d6.weapons(name) VALUES('x');", 3)]
    [InlineData("INSERT INTO db2d6.rooms(id, roll) VALUES(1, 2);", 3)]
    [InlineData("INSERT INTO db2d6.magic_potions(potion_type) VALUES('x');", 3)]
    // Values
    [InlineData("INSERT INTO db2d6.weapons(id, name) VALUES(1, 'again');", 3)]
    [InlineData("INSERT INTO db2d6.weapons(id, name) VALUES(0, 'x');", 3)]
    [InlineData("INSERT INTO db2d6.weapons(id, name)\nVALUES(2, 'x'),\n(3);", 5)]
    [InlineData("INSERT INTO db2d6.weapons(id, name) VALUES(2, 'x', 'y');", 3)]
    [InlineData("INSERT INTO db2d6.weapons(id, name)\nVALUES(2, \"x\");", 4)]
    [InlineData("INSERT INTO db2d6.weapons(id, name)\nVALUES(2, 'a' 'b');", 4)]
    [InlineData("INSERT INTO db2d6.weapons(id, name)\nVALUES(2, CONCAT('a', 'b'));", 4)]
    [InlineData("INSERT INTO db2d6.weapons(id, name)\nVALUES(2, 'a\\nb');", 4)]
    [InlineData("INSERT INTO db2d6.weapons(id, name)\nVALUES(2, 'open);\n\n", 4)]
    [InlineData("INSERT INTO db2d6.weapons(id, name)\nVALUES(2.5, 'x');", 4)]
    [InlineData("INSERT INTO db2d6.weapons(id, name)\nVALUES('2', 'x');", 4)]
    [InlineData("INSERT INTO db2d6.weapons(id, name)\nVALUES(2, 3);", 4)]
    [InlineData("INSERT INTO db2d6.weapons(id, name)\nVALUES(NULL, 'x');", 4)]
    [InlineData("INSERT INTO db2d6.rooms(is_unique) VALUES(1);", 3)]
    [InlineData("INSERT INTO db2d6.rooms(is_unique) VALUES(TRUE);", 3)]
    [InlineData("INSERT INTO db2d6.rooms(roll) VALUES(99999999999);", 3)]
    [InlineData("INSERT INTO db2d6.magic_potions(potion_type, modifier) VALUES(NULL, 'x');", 3)]
    // Ends
    [InlineData("INSERT INTO db2d6.weapons(id, name) VALUES(2, 'x')", 3)]
    [InlineData("INSERT INTO db2d6.weapons(id, name) VALUES(2, 'x') ON DUPLICATE KEY UPDATE name = 'y';", 3)]
    [InlineData("INSERT INTO db2d6.weapons(id, name) VALUES(2, 'x'),;", 3)]
    public void Read_RefusesAnythingElse_WithTheLineNumber(string statement, int line)
    {
        var failure = Assert.Throws<SqlContentException>(() => SqlContentReader.Read(Start + statement));

        Assert.Equal(line, failure.Line);
        Assert.Contains($"line {line}:", failure.Message);
    }

    [Fact]
    public void Read_CountsTheLinesInsideAString()
    {
        var failure = Assert.Throws<SqlContentException>(() =>
            SqlContentReader.Read("INSERT INTO db2d6.weapons(id, name) VALUES(1, 'two\r\nlines');\r\nDROP TABLE x;"));

        Assert.Equal(3, failure.Line);
    }
}
