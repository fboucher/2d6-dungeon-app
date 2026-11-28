namespace c5m._2d6Dungeon;
using c5m._2d6Dungeon.Game;

public class Adventure
{
    public int Id { get; set; } = 0;
    public string Name { get; set; } = string.Empty;
    public Adventurer Adventurer { get; set; }
    public Dungeon Dungeon { get; set; }
    public CombatState? CombatState { get; set; }
    GameTurn? GameTurn { get; set; }
    public string Notes { get; set; } = string.Empty;
    public string Journal { get; set; } = string.Empty;


    public Adventure()
    {
        Adventurer = new Adventurer(CreationTools.GetAdventurerName());
        Dungeon = new Dungeon();
        Name = $"{Adventurer.Name} adventure";
    }

    /// <summary>
    /// Loads an adventure from its row. The row IDs win over the IDs inside the save blob: <see cref="Id"/> is the
    /// row's id, and a linked row (adventurer_id greater than 0) gives the embedded adventurer its ID, so saving
    /// again keeps the link. An unlinked row (adventurer_id 0) is left as stored: no adventurer is ever matched
    /// by name or content (docs/adr/0001-offline-data-storage.md, "Embedded IDs").
    /// </summary>
    public Adventure(AdventureDTO preview){

        Adventurer = new Adventurer();
        Dungeon = new Dungeon();
        Id = preview.id;
        Name = preview.name;

        if(string.IsNullOrEmpty(preview.serialiazedObj)){
            // todo: what should happens
        }
        else{
            Adventure aComplete = SaveCodec.DecodeAdventure(preview.serialiazedObj);
            Name = aComplete.Name;
            // The live character sheet; a save can hold an explicit null, and there is nothing to repair then.
            Adventurer = aComplete.Adventurer is { } sheet ? AdventurerLoadRules.ApplyEmbedded(sheet) : null!;
            Dungeon = aComplete.Dungeon;
            GameTurn = aComplete.GameTurn;
            Notes = aComplete.Notes;
            Journal = aComplete.Journal;
        }

        if (preview.adventurer_id > 0 && Adventurer is not null)
        {
            Adventurer.Id = preview.adventurer_id;
        }
    }

    public void AppendJournal(string logText)
    {
        var timestamp = SaveTimestamp.Now();
        if (string.IsNullOrWhiteSpace(Journal))
        {
            Journal = $"[{timestamp}] {logText}";
        }
        else
        {
            Journal += $"\n[{timestamp}] {logText}";
        }
    }

    public static string FormatRoomEntryJournal(MappedRoom room)
    {
        return $"Entered room: {room.DisplayName}";
    }

    public void AppendRoomEntryJournal(MappedRoom room)
    {
        AppendJournal(FormatRoomEntryJournal(room));
    }

}
