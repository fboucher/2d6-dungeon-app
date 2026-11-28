using System.Globalization;

namespace c5m._2d6Dungeon;

/// <summary>
/// Format of stored dates and journal timestamps: local time, "yyyy-MM-dd HH:mm", in the invariant culture
/// so the device calendar and separators never change what is saved.
/// </summary>
public static class SaveTimestamp
{
    public static string Format(DateTime value) => value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    public static string Now() => Format(DateTime.Now);
}
