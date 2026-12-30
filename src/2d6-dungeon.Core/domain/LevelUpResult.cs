namespace c5m._2d6Dungeon.Game;

/// <summary>
/// What a level-up changed, for the journal and the UI.
/// </summary>
public record LevelUpResult(
    int FromLevel,
    int ToLevel,
    string Title,
    WeaponManoeuvre? AddedManoeuvre,
    WeaponManoeuvre? DroppedManoeuvre)
{
    /// <summary>A one-line summary such as "Reached level 4, Skilful."</summary>
    public string ToJournalText(string adventurerName)
    {
        var text = $"{adventurerName} reached level {ToLevel}, {Title}.";
        if (AddedManoeuvre is not null && DroppedManoeuvre is not null)
            text += $" Swapped {DroppedManoeuvre.Description} for {AddedManoeuvre.Description}.";
        else if (AddedManoeuvre is not null)
            text += $" Learned {AddedManoeuvre.Description}.";
        return text;
    }
}
