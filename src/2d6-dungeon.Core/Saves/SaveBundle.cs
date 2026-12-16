using c5m._2d6Dungeon.Game;

namespace c5m._2d6Dungeon;

/// <summary>
/// The content of a save file after <see cref="SaveBundleReader"/> validated it: decoded, repaired as an
/// embedded adventurer is on load, and with every adventure linked to an adventurer of this bundle.
/// Providers write it as new records; the IDs it holds are ignored.
/// </summary>
public sealed class SaveBundle
{
    public SaveBundle(IReadOnlyList<SaveBundleAdventurer> adventurers, IReadOnlyList<SaveBundleAdventure> adventures)
    {
        Adventurers = adventurers;
        Adventures = adventures;
    }

    /// <summary>File order, including adventurers created for adventures that had no usable link.</summary>
    public IReadOnlyList<SaveBundleAdventurer> Adventurers { get; }

    /// <summary>File order.</summary>
    public IReadOnlyList<SaveBundleAdventure> Adventures { get; }
}

/// <summary>An adventurer to create. <see cref="Ref"/> is unique in the bundle and is what adventures point to.</summary>
public sealed class SaveBundleAdventurer
{
    public SaveBundleAdventurer(int reference, Adventurer character)
    {
        Ref = reference;
        Character = character;
    }

    public int Ref { get; }

    public Adventurer Character { get; }
}

/// <summary>An adventure to create, linked to the bundle adventurer whose <see cref="SaveBundleAdventurer.Ref"/> is <see cref="AdventurerRef"/>.</summary>
public sealed class SaveBundleAdventure
{
    public SaveBundleAdventure(int adventurerRef, string lastSavedDateTime, Adventure game)
    {
        AdventurerRef = adventurerRef;
        LastSavedDateTime = lastSavedDateTime;
        Game = game;
    }

    public int AdventurerRef { get; }

    /// <summary>Kept from the file; the provider writes it as is.</summary>
    public string LastSavedDateTime { get; }

    public Adventure Game { get; }
}
