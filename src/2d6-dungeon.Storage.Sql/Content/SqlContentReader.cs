using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;

namespace c5m._2d6Dungeon;

/// <summary>
/// Strict reader of database/scripts/2-data.sql. It accepts only what that file uses and throws, with a line
/// number, on anything else (docs/adr/0001-offline-data-storage.md, "Reading 2-data.sql"):
/// <list type="bullet">
/// <item>"--" comments and whitespace (LF or CRLF);</item>
/// <item>INSERT INTO db2d6.&lt;table&gt; (&lt;columns&gt;) VALUES (...)[, (...)];</item>
/// <item>integer, true, false, NULL and single-quoted string literals, with '' and the escapes \', \\ and \".</item>
/// </list>
/// A content change that needs more SQL than this must extend the reader in the same pull request.
/// Rows come out as MySQL would store them in an empty database: IDs and missing columns included.
/// </summary>
public static class SqlContentReader
{
    private const string DatabasePrefix = "db2d6.";

    /// <summary>Reads a content script.</summary>
    /// <returns>Every table of <see cref="ContentSchema.Tables"/> by name; a table without INSERT has no rows.</returns>
    /// <exception cref="SqlContentException">The script is outside the accepted grammar or does not fit the schema.</exception>
    public static IReadOnlyDictionary<string, ContentTable> Read(string sql)
    {
        var rows = ContentSchema.Tables.ToDictionary(table => table.Name, _ => new SortedDictionary<int, ContentRow>(), StringComparer.Ordinal);
        var scanner = new Scanner(sql);

        while (!scanner.AtEnd())
        {
            ReadInsert(scanner, rows);
        }

        return ContentSchema.Tables.ToDictionary(
            table => table.Name,
            table => new ContentTable(table, rows[table.Name].Values.ToList().AsReadOnly()),
            StringComparer.Ordinal);
    }

    private static void ReadInsert(Scanner scanner, Dictionary<string, SortedDictionary<int, ContentRow>> rows)
    {
        scanner.Keyword("INSERT");
        scanner.Keyword("INTO");
        scanner.Literal(DatabasePrefix);

        var tableLine = scanner.Line;
        var tableName = scanner.Identifier("a table name");
        var table = ContentSchema.Tables.FirstOrDefault(t => t.Name == tableName)
                    ?? throw new SqlContentException(tableLine, $"unknown content table '{tableName}'.");

        var columns = ReadColumns(scanner, table);

        scanner.Keyword("VALUES");
        do
        {
            ReadRow(scanner, table, columns, rows[table.Name]);
        }
        while (scanner.TrySymbol(','));

        scanner.Symbol(';');
    }

    private static List<ContentColumn> ReadColumns(Scanner scanner, ContentTableDefinition table)
    {
        var columns = new List<ContentColumn>();

        scanner.Symbol('(');
        do
        {
            scanner.SkipTrivia();
            var line = scanner.Line;
            var name = scanner.Identifier("a column name");
            var column = table.Columns.FirstOrDefault(c => c.Name == name)
                         ?? throw new SqlContentException(line, $"table '{table.Name}' has no column '{name}'.");

            if (columns.Contains(column))
                throw new SqlContentException(line, $"column '{name}' is listed twice.");

            // MySQL would number the following rows from the explicit value; the file has no need for that.
            if (table.AutoIncrement && name == ContentSchema.IdColumn)
                throw new SqlContentException(line, $"table '{table.Name}' numbers its rows itself; do not give an id.");

            columns.Add(column);
        }
        while (scanner.TrySymbol(','));

        scanner.Symbol(')');

        // A column that cannot be null and has no default must be given; AUTO_INCREMENT fills its own id
        var missing = table.Columns.FirstOrDefault(c =>
            !c.Nullable && c.Default is null && !columns.Contains(c)
            && !(table.AutoIncrement && c.Name == ContentSchema.IdColumn));
        if (missing is not null)
            throw new SqlContentException(scanner.Line, $"table '{table.Name}' needs a value for column '{missing.Name}'.");

        return columns;
    }

    private static void ReadRow(Scanner scanner, ContentTableDefinition table, List<ContentColumn> columns,
        SortedDictionary<int, ContentRow> rows)
    {
        scanner.Symbol('(');
        var rowLine = scanner.Line;
        var values = table.Columns.ToDictionary(c => c.Name, c => c.Default, StringComparer.Ordinal);

        for (var i = 0; i < columns.Count; i++)
        {
            if (i > 0)
            {
                scanner.Symbol(',', $"expected {columns.Count} values");
            }

            values[columns[i].Name] = ReadValue(scanner, columns[i]);
        }

        scanner.Symbol(')', $"expected {columns.Count} values");

        // Rows are append-only (ADR 0001), so file order gives the same IDs as AUTO_INCREMENT on an empty database.
        var id = table.AutoIncrement ? rows.Count + 1 : (int)values[ContentSchema.IdColumn]!;
        values[ContentSchema.IdColumn] = id;

        // Content IDs start at 1; MySQL gives 0 a meaning of its own in numbered columns.
        if (id <= 0)
            throw new SqlContentException(rowLine, $"table '{table.Name}' has an id that is not positive: {id}.");

        if (!rows.TryAdd(id, new ContentRow(id, new ReadOnlyDictionary<string, object?>(values))))
            throw new SqlContentException(rowLine, $"table '{table.Name}' has id {id} twice.");
    }

    private static object? ReadValue(Scanner scanner, ContentColumn column)
    {
        scanner.SkipTrivia();
        var line = scanner.Line;
        var value = scanner.Value();

        var fits = value switch
        {
            null => column.Nullable,
            int => column.Type == ContentType.Integer,
            bool => column.Type == ContentType.Boolean,
            string => column.Type == ContentType.Text,
            _ => false
        };

        return fits
            ? value
            : throw new SqlContentException(line,
                $"column '{column.Name}' ({column.Type}{(column.Nullable ? string.Empty : ", not null")}) cannot hold {value ?? "NULL"}.");
    }

    /// <summary>Position in the script. Every method skips whitespace and comments before it reads.</summary>
    private sealed class Scanner(string text)
    {
        private int position;

        public int Line { get; private set; } = 1;

        private bool Ended => position >= text.Length;

        private char Peek(int offset = 0) => position + offset < text.Length ? text[position + offset] : '\0';

        private char Take()
        {
            var c = text[position++];
            if (c == '\n')
                Line++;
            return c;
        }

        private static bool IsSpace(char c) => c is ' ' or '\t' or '\r' or '\n';

        private static bool IsWord(char c) => char.IsAsciiLetterOrDigit(c) || c == '_';

        public void SkipTrivia()
        {
            while (!Ended)
            {
                if (IsSpace(Peek()))
                {
                    Take();
                }
                // As in MySQL, "--" starts a comment only when whitespace or the end of the file follows.
                else if (Peek() == '-' && Peek(1) == '-' && (position + 2 >= text.Length || IsSpace(Peek(2))))
                {
                    while (!Ended && Peek() != '\n')
                        Take();
                }
                else
                {
                    return;
                }
            }
        }

        public bool AtEnd()
        {
            SkipTrivia();
            return Ended;
        }

        public void Keyword(string keyword)
        {
            SkipTrivia();
            var line = Line;
            var word = Word();
            if (word != keyword)
                throw new SqlContentException(line, $"expected {keyword}, found {Describe(word)}.");
        }

        public void Literal(string literal)
        {
            SkipTrivia();
            if (string.CompareOrdinal(text, position, literal, 0, literal.Length) != 0)
                throw new SqlContentException(Line, $"expected '{literal}'.");

            position += literal.Length;
        }

        public string Identifier(string what)
        {
            SkipTrivia();
            var word = Word();
            return word.Length > 0 ? word : throw new SqlContentException(Line, $"expected {what}, found {Describe(word)}.");
        }

        public bool TrySymbol(char symbol)
        {
            SkipTrivia();
            if (Peek() != symbol)
                return false;

            Take();
            return true;
        }

        public void Symbol(char symbol, string? context = null)
        {
            if (!TrySymbol(symbol))
            {
                var prefix = context is null ? string.Empty : context + ": ";
                throw new SqlContentException(Line, $"{prefix}expected '{symbol}', found {Describe(string.Empty)}.");
            }
        }

        /// <summary>One literal: an int, a bool, a string or null.</summary>
        public object? Value()
        {
            SkipTrivia();

            if (Peek() == '\'')
                return QuotedText();

            var line = Line;
            var sign = string.Empty;
            if (Peek() == '-' && char.IsAsciiDigit(Peek(1)))
            {
                Take();
                sign = "-";
            }

            var word = Word();
            if (word.Length > 0 && word.All(char.IsAsciiDigit)
                && int.TryParse(sign + word, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number))
                return number;

            if (sign.Length == 0)
            {
                switch (word)
                {
                    case "true": return true;
                    case "false": return false;
                    case "NULL": return null;
                }
            }

            throw new SqlContentException(line,
                $"expected an integer, true, false, NULL or a quoted string, found {Describe(sign + word)}.");
        }

        private string QuotedText()
        {
            var startLine = Line;
            var value = new StringBuilder();
            Take();

            while (!Ended)
            {
                var c = Take();
                if (c == '\'')
                {
                    if (Peek() != '\'')
                        return value.ToString();

                    value.Append(Take());
                }
                else if (c == '\\')
                {
                    if (Peek() is not ('\'' or '\\' or '"'))
                        throw new SqlContentException(Line, $"unsupported escape '\\{Peek()}' in a string.");

                    value.Append(Take());
                }
                else
                {
                    value.Append(c);
                }
            }

            throw new SqlContentException(startLine, "the string that starts here is not closed.");
        }

        private string Word()
        {
            var start = position;
            while (!Ended && IsWord(Peek()))
                position++;

            return text[start..position];
        }

        private string Describe(string word) =>
            word.Length > 0 ? $"'{word}'" : Ended ? "the end of the file" : $"'{Peek()}'";
    }
}
