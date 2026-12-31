namespace c5m._2d6Dungeon;

public enum ContentType
{
    Integer,
    Boolean,
    Text
}

/// <summary>A content column as declared in database/scripts/1-schema.sql.</summary>
/// <param name="Default">The value of a column an INSERT leaves out.</param>
/// <param name="Nullable">False for NOT NULL columns and the primary key.</param>
public sealed record ContentColumn(string Name, ContentType Type, object? Default = null, bool Nullable = true);

/// <summary>A content table as declared in database/scripts/1-schema.sql.</summary>
/// <param name="AutoIncrement">True when the file gives no IDs: rows are numbered 1..n in file order.</param>
public sealed record ContentTableDefinition(string Name, bool AutoIncrement, IReadOnlyList<ContentColumn> Columns);

/// <summary>
/// The eight content tables of database/scripts/1-schema.sql: what <see cref="SqlContentReader"/> accepts,
/// and the defaults it applies. The MySQL parity test compares these definitions with a real MySQL 8.0.
/// </summary>
public static class ContentSchema
{
    public const string IdColumn = "id";

    public static IReadOnlyList<ContentTableDefinition> Tables { get; } = new[]
    {
        Table("meta_table",
            Text("code"), Text("name"), Integer("level", 0)),
        Table("armour_pieces",
            Text("name"), Text("dice_set", "1"), Text("modifier"), Boolean("is_initial", false)),
        Table("magic_potions",
            Required("potion_type"), Required("modifier"), Text("duration"), Text("cost")),
        Table("magic_scrolls",
            Required("scroll_type"), Required("description"), Text("duration"), Text("orbit"), Text("dispel_doubles"),
            Text("cost"), Text("fail"), Required("modifier"), Boolean("is_initial", false)),
        Table("rooms",
            Integer("roll", 0), Integer("level", 1), Text("size"), Text("room_type"), Text("description"),
            Text("encounter"), Text("exits"), Boolean("is_unique", false)),
        new ContentTableDefinition("weapons", AutoIncrement: false, new[] { Id(), Text("name") }),
        Table("weapon_manoeuvres",
            Integer("level", 0), Integer("weapon_id"), Text("dice_set", "1-1"), Text("description"), Text("modifier"),
            Boolean("is_initial", false)),
        Table("creatures",
            Required("name"), Integer("level", 1), Required("creature_type"), Integer("health_points", 1),
            Integer("experience", 0), Integer("shift_points", 0), Text("treasure"), Text("interrupt1"),
            Text("interrupt2"), Text("manoeuvre1"), Text("manoeuvre2"), Text("description"),
            Text("prime_attack_rolls"), Text("mishap_attack_rolls"))
    };

    private static ContentTableDefinition Table(string name, params ContentColumn[] columns) =>
        new(name, AutoIncrement: true, columns.Prepend(Id()).ToArray());

    private static ContentColumn Id() => new(IdColumn, ContentType.Integer, Nullable: false);

    private static ContentColumn Integer(string name, int? defaultValue = null) => new(name, ContentType.Integer, defaultValue);

    private static ContentColumn Boolean(string name, bool defaultValue) => new(name, ContentType.Boolean, defaultValue);

    private static ContentColumn Text(string name, string? defaultValue = null) => new(name, ContentType.Text, defaultValue);

    /// <summary>NOT NULL without a default: every INSERT must give it.</summary>
    private static ContentColumn Required(string name) => new(name, ContentType.Text, Nullable: false);
}
