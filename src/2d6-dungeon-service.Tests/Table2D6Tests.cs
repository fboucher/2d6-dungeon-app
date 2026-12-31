using System.Text.Json;
using c5m._2d6Dungeon;
using c5m._2d6Dungeon.domain;
using Microsoft.Extensions.Logging.Abstractions;

namespace _2d6_dungeon_service.Tests;

/// <summary>
/// Tests for SimpleTable2D6Row numeric roll sort key parsing and ordering,
/// covering single numbers (1..12), 2D6 combination rolls (1-1..6-6),
/// reverse sorting, and all CSV tables embedded in Core.
/// </summary>
public class Table2D6Tests
{
    [Fact]
    public void RollSortKey_PlainNumbersUpTo12_SortsNumericallyAscendingAndDescending()
    {
        // Arrange: start in lexicographic order where "10", "11", "12" precede "2"
        var rows = new List<SimpleTable2D6Row>
        {
            new() { Roll = "1", Description = "One" },
            new() { Roll = "10", Description = "Ten" },
            new() { Roll = "11", Description = "Eleven" },
            new() { Roll = "12", Description = "Twelve" },
            new() { Roll = "2", Description = "Two" },
            new() { Roll = "3", Description = "Three" },
            new() { Roll = "4", Description = "Four" },
            new() { Roll = "5", Description = "Five" },
            new() { Roll = "6", Description = "Six" },
            new() { Roll = "7", Description = "Seven" },
            new() { Roll = "8", Description = "Eight" },
            new() { Roll = "9", Description = "Nine" }
        };

        var expectedAscending = new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11", "12" };
        var expectedDescending = expectedAscending.Reverse().ToArray();

        // Act
        var ascending = rows.AsQueryable().OrderBy(r => r.RollSortKey).Select(r => r.Roll).ToArray();
        var descending = rows.AsQueryable().OrderByDescending(r => r.RollSortKey).Select(r => r.Roll).ToArray();

        // Assert
        Assert.Equal(expectedAscending, ascending);
        Assert.Equal(expectedDescending, descending);
    }

    [Fact]
    public void RollSortKey_CombinationRolls_SortsByPrimaryThenSecondaryAscendingAndDescending()
    {
        // Arrange
        var expectedAscending = new List<string>();
        for (var primary = 1; primary <= 6; primary++)
        {
            for (var secondary = 1; secondary <= 6; secondary++)
            {
                expectedAscending.Add($"{primary}-{secondary}");
            }
        }

        // Reverse-ordered input to verify sorting reconstructs full 1-1 .. 6-6 sequence
        var rows = expectedAscending
            .AsEnumerable()
            .Reverse()
            .Select(roll => new SimpleTable2D6Row { Roll = roll, Description = $"Desc {roll}" })
            .ToList();

        var expectedDescending = expectedAscending.AsEnumerable().Reverse().ToArray();

        // Act
        var ascending = rows.AsQueryable().OrderBy(r => r.RollSortKey).Select(r => r.Roll).ToArray();
        var descending = rows.AsQueryable().OrderByDescending(r => r.RollSortKey).Select(r => r.Roll).ToArray();

        // Assert
        Assert.Equal(expectedAscending, ascending);
        Assert.Equal(expectedDescending, descending);
    }

    [Fact]
    public void SimpleTable2D6Row_JsonSerialization_DoesNotChangeWireShape()
    {
        // Arrange
        var row = new SimpleTable2D6Row { Roll = "10", Description = "Test item" };

        // Act
        var json = JsonSerializer.Serialize(row);
        using var doc = JsonDocument.Parse(json);
        var propertyNames = doc.RootElement.EnumerateObject().Select(p => p.Name).ToArray();

        // Assert
        Assert.Equal(new[] { "Roll", "Description" }, propertyNames);
    }

    [Fact]
    public async Task AllCsvTables_LoadAndSortAscendingAndDescendingWithoutThrowing()
    {
        // Arrange
        using var httpClient = new HttpClient();
        var service = new D6Service(httpClient, NullLogger<D6Service>.Instance);
        var tableCodes = GameTables.GetTableCodes();

        Assert.Equal(53, tableCodes.Count);

        SimpleTable2D6? plainNumberTable = null;
        SimpleTable2D6? combinationRollTable = null;

        // Act & Assert
        foreach (var tableCode in tableCodes)
        {
            var table = await service.GetTableData(tableCode);

            Assert.NotNull(table);
            Assert.NotEmpty(table.Rows);

            var asc = table.Rows.AsQueryable().OrderBy(r => r.RollSortKey).Select(r => r.Roll).ToArray();
            var desc = table.Rows.AsQueryable().OrderByDescending(r => r.RollSortKey).Select(r => r.Roll).ToArray();

            Assert.Equal(asc.Reverse(), desc);

            if (tableCode == "bst1")
            {
                plainNumberTable = table;
            }
            else if (tableCode == "iaut1")
            {
                combinationRollTable = table;
            }
        }

        // Spot-check plain-number table (2..12)
        Assert.NotNull(plainNumberTable);
        var bstAscending = plainNumberTable.Rows.AsQueryable().OrderBy(r => r.RollSortKey).Select(r => r.Roll).ToArray();
        Assert.Equal(new[] { "2", "3", "4", "5", "6", "7", "8", "9", "10", "11", "12" }, bstAscending);

        // Spot-check combination-roll table (1-1..6-6)
        Assert.NotNull(combinationRollTable);
        var iautAscending = combinationRollTable.Rows.AsQueryable().OrderBy(r => r.RollSortKey).Select(r => r.Roll).ToArray();
        Assert.Equal("1-1", iautAscending.First());
        Assert.Equal("1-6", iautAscending[5]);
        Assert.Equal("2-1", iautAscending[6]);
        Assert.Equal("6-6", iautAscending.Last());

        var krelasRow = Assert.Single(combinationRollTable.Rows, r => r.Roll == "5-2");
        Assert.Contains("ART2", krelasRow.Description);
        Assert.DoesNotContain("ARYT2", krelasRow.Description);

        // Spot-check newly added ART2 table
        var art2 = await service.GetTableData("art2");
        Assert.NotNull(art2);
        Assert.Equal(new[] { "Roll", "Item" }, art2.Headers);
        Assert.Equal(6, art2.Rows.Count);
        Assert.Equal("LEATHER BREAST PLATE", art2.Rows[0].Description);
        Assert.Equal("WOODEN SHIELD", art2.Rows[5].Description);
    }

    [Theory]
    [InlineData("does-not-exist")]
    [InlineData("BST1")] // codes are case-sensitive
    [InlineData("../bst1")]
    public async Task GameTables_WithAnUnknownCode_ReturnsNull(string tableCode)
    {
        Assert.Null(await GameTables.ReadAsync(tableCode));
    }

    [Fact]
    public async Task GameTables_ReadFromAStream_KeepsTheTwoColumnParsing()
    {
        // BOM, CRLF, quotes around the description, and a third column that is ignored
        var bytes = System.Text.Encoding.UTF8.GetPreamble()
            .Concat(System.Text.Encoding.UTF8.GetBytes("Roll | Description\r\n1|\"Quoted\"|extra\r\n"))
            .ToArray();

        var table = await GameTables.ReadAsync("sample", new MemoryStream(bytes));

        Assert.NotNull(table);
        Assert.Equal(new[] { "Roll", "Description" }, table.Headers);
        var row = Assert.Single(table.Rows);
        Assert.Equal("1", row.Roll);
        Assert.Equal("Quoted", row.Description);
    }
}
