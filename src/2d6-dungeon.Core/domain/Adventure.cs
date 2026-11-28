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

    public Adventure(AdventureDTO preview){

        Adventurer = new Adventurer();
        Dungeon = new Dungeon();
        Name = preview.name;

        if(string.IsNullOrEmpty(preview.serialiazedObj)){
            // todo: what should happens
        }
        else{
            Adventure aComplete = SaveCodec.DecodeAdventure(preview.serialiazedObj);
            Id = aComplete.Id;
            Name = aComplete.Name;
            // The live character sheet; a save can hold an explicit null, and there is nothing to repair then.
            Adventurer = aComplete.Adventurer is { } sheet ? AdventurerLoadRules.ApplyEmbedded(sheet) : null!;
            Dungeon = aComplete.Dungeon;
            GameTurn = aComplete.GameTurn;
            Notes = aComplete.Notes;
            Journal = aComplete.Journal;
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
