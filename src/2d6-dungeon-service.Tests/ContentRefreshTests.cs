using System.Text.RegularExpressions;
using c5m._2d6Dungeon;

namespace _2d6_dungeon_service.Tests;

/// <summary>
/// The manual content refresh of an existing MySQL install (docs/content-refresh.md, ADR 0001). These are rules
/// about the files of the repository, checked without a database: what the refresh drops, where it lives and
/// that the database image ships it. Running it against MySQL is not covered here.
/// </summary>
public class ContentRefreshTests
{
    /// <summary>The player data. The refresh must never touch these.</summary>
    private static readonly string[] SaveTables = { "adventurers", "adventures" };

    private static readonly string Root = FindRepositoryRoot();

    [Fact]
    public void RefreshScript_IsASingleDrop_OfEveryTableOfTheSchema_ExceptTheSaves()
    {
        var statement = Assert.Single(Statements("database", "upgrade", "refresh-content.sql"));
        var drop = Regex.Match(statement, @"^DROP TABLE IF EXISTS (?<tables>db2d6\.\w+(?: ?, ?db2d6\.\w+)*)$");
        Assert.True(drop.Success, $"Not a plain DROP TABLE IF EXISTS of db2d6 tables: {statement}");

        var dropped = drop.Groups["tables"].Value.Split(',').Select(name => name.Trim()["db2d6.".Length..]);

        // A content table added to 1-schema.sql and not to the refresh script fails here
        Assert.Equal(Sorted(SchemaTables().Except(SaveTables)), Sorted(dropped));
    }

    [Fact]
    public void Schema_HoldsTheContentTablesTheReaderKnows_AndTheSaveTables()
    {
        Assert.Equal(
            Sorted(ContentSchema.Tables.Select(table => table.Name).Concat(SaveTables)),
            Sorted(SchemaTables()));
    }

    [Fact]
    public void RowCountsScript_ReadsEveryTable_AndDoesNothingElse()
    {
        var statement = Assert.Single(Statements("database", "upgrade", "row-counts.sql"));

        var counted = statement.Split(" UNION ALL ").Select(select =>
        {
            var match = Regex.Match(select,
                @"^SELECT '(?<name>\w+)' AS table_name, COUNT\(\*\) AS row_count FROM db2d6\.\k<name>$");
            Assert.True(match.Success, $"Not a row count: {select}");
            return match.Groups["name"].Value;
        });

        Assert.Equal(Sorted(SchemaTables()), Sorted(counted));
    }

    /// <summary>
    /// MySQL runs everything in database/scripts/ on first start, and the refresh procedure feeds exactly these
    /// two files after the drop. A file added here must be considered for both.
    /// </summary>
    [Fact]
    public void InitScripts_AreOnlyTheSchemaAndTheData()
    {
        var scripts = Path.Combine(Root, "database", "scripts");

        var files = Directory.EnumerateFileSystemEntries(scripts, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(scripts, path));

        Assert.Equal(new[] { "1-schema.sql", "2-data.sql" }, Sorted(files));
    }

    [Fact]
    public void DatabaseImage_ShipsTheUpgradeFolder_OutsideTheInitFolder()
    {
        var copies = DatabaseImageCopies();

        Assert.Contains("database/upgrade/ /upgrade/", copies);
        Assert.Equal(
            new[] { "database/scripts/ /docker-entrypoint-initdb.d/" },
            copies.Where(copy => copy.Contains("docker-entrypoint-initdb.d")));
    }

    [Fact]
    public void Documentation_RefreshCommands_RunTheThreeFilesInOrder_AndStopAtTheFirstFailure()
    {
        var commands = Documentation().Split('\n').Where(line => line.Contains("< /upgrade/refresh-content.sql")).ToList();

        Assert.NotEmpty(commands);
        Assert.All(commands, command => Assert.Matches(
            @"mysql -uroot < /upgrade/refresh-content\.sql && mysql -uroot < \S+/1-schema\.sql && " +
            @"mysql -uroot < \S+/2-data\.sql && echo Content refreshed'",
            command));
    }

    [Fact]
    public void Documentation_ExpectedRowCounts_MatchTheContent()
    {
        var documented = Regex.Matches(Documentation(), @"^\| (?<table>[a-z_]+) \| (?<count>\d+) \|\r?$", RegexOptions.Multiline)
            .Select(match => $"{match.Groups["table"].Value} {match.Groups["count"].Value}");

        var content = SqlContentReader.Read(GameContent.ReadEmbeddedSql())
            .Select(table => $"{table.Key} {table.Value.Rows.Count}");

        Assert.Equal(Sorted(content), Sorted(documented));
    }

    private static string[] Sorted(IEnumerable<string> values) => values.Order(StringComparer.Ordinal).ToArray();

    private static string Read(params string[] path) => File.ReadAllText(Path.Combine([Root, .. path]));

    private static string Documentation() => Read("docs", "content-refresh.md");

    /// <summary>
    /// The statements of a script without its "-- " comment lines, whitespace collapsed. Only for scripts with
    /// no semicolon inside a literal; any other kind of comment stays and fails the patterns above.
    /// </summary>
    private static List<string> Statements(params string[] path)
    {
        var code = Regex.Replace(Read(path), @"^[ \t]*--(?:[ \t\r].*)?$", string.Empty, RegexOptions.Multiline);

        return code.Split(';')
            .Select(statement => Regex.Replace(statement, @"\s+", " ").Trim())
            .Where(statement => statement.Length > 0)
            .ToList();
    }

    /// <summary>
    /// The tables 1-schema.sql creates. Every statement has to be a CREATE ... IF NOT EXISTS: the refresh
    /// runs this file on a database that holds saves.
    /// </summary>
    private static List<string> SchemaTables()
    {
        var tables = new List<string>();
        foreach (var statement in Statements("database", "scripts", "1-schema.sql"))
        {
            if (statement == "CREATE DATABASE IF NOT EXISTS db2d6")
            {
                continue;
            }

            var create = Regex.Match(statement, @"^CREATE TABLE IF NOT EXISTS db2d6\.(?<name>\w+) ?\(");
            Assert.True(create.Success, $"1-schema.sql has a statement the content refresh does not allow for: {statement}");
            tables.Add(create.Groups["name"].Value);
        }

        return tables;
    }

    /// <summary>The "source destination" of each COPY and ADD in the final stage of database/Dockerfile.</summary>
    private static List<string> DatabaseImageCopies()
    {
        var instructions = Regex.Replace(Read("database", "Dockerfile").ReplaceLineEndings("\n"), @"\\\n", " ")
            .Split('\n')
            .Select(line => Regex.Replace(line, @"\s+", " ").Trim())
            .Where(line => line.Length > 0 && !line.StartsWith('#'))
            .ToList();
        var finalStage = instructions.FindLastIndex(line => line.StartsWith("FROM ", StringComparison.OrdinalIgnoreCase));

        return instructions.Skip(finalStage + 1)
            .Select(line => Regex.Match(line, @"^(?:COPY|ADD) (?:--\S+ )*(?<arguments>.+)$", RegexOptions.IgnoreCase))
            .Where(match => match.Success)
            .Select(match => match.Groups["arguments"].Value)
            .ToList();
    }

    private static string FindRepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "database", "scripts", "1-schema.sql")))
            {
                return folder.FullName;
            }
        }

        throw new InvalidOperationException($"No repository root above '{AppContext.BaseDirectory}'.");
    }
}
