using c5m._2d6Dungeon.Game;

namespace c5m._2d6Dungeon.UI.Components.Dialogues;

/// <summary>
/// The adventurer to level up, and the manoeuvre choice made in <see cref="LevelUpDialog"/>.
/// </summary>
public class LevelUpDialogData
{
    public required Game.Adventurer Adventurer { get; init; }

    /// <summary>The manoeuvre to learn, or null to keep the current ones.</summary>
    public WeaponManoeuvre? NewManoeuvre { get; set; }

    /// <summary>The manoeuvre to give up for <see cref="NewManoeuvre"/>, or null to fill a free slot.</summary>
    public WeaponManoeuvre? DroppedManoeuvre { get; set; }
}
