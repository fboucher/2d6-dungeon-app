using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;


namespace c5m._2d6Dungeon;

public class GameTurn
{
    public bool IsFinished { get; set; } = false;
    public MappedRoom? CurrentRoom { get; set; }
    public ActionType NextAction { get; set; } = ActionType.RollForARoom;
    public DiceResult? LastDiceResult { get; set; }
    public string? Message { get; set; }

    public ID6Service? d6Service;

    /// <summary>The die this turn re-rolls with; tests replace it on their own instance.</summary>
    public Func<int> RollDie { get; init; } = DiceResult.DefaultRollDie;

    public async Task<GameTurn> ContinueTurn(DiceResult dResult, Dungeon dungeon)
    {
        switch(NextAction){
            case(ActionType.StartDungeonLevel): StartDungeonLevel(dResult);
                break;
            case(ActionType.RollForARoom): RolledForRoom(dResult);
                break;
            case(ActionType.DoubleSizedRoom): FinishDoubleSizedRoom(dResult);
                break;
            case(ActionType.RollForExits): RollForExits(dResult);
                break;
            case(ActionType.RollForLocks): RollForLocks(dResult);
                break;
            case(ActionType.RollRoomDefinition): 
                int area = CurrentRoom!.Width * CurrentRoom.Height;
                await RollRoomDefinition(area, dResult, dungeon);
                break;
        };
        return this;
    }

    private void StartDungeonLevel(DiceResult dResult)
    {
        LastDiceResult = dResult;
        int area = LastDiceResult.PrimaryDice * LastDiceResult.SecondaryDice;
        if(area > 12){
            LastDiceResult.PrimaryDice =  (int)Math.Ceiling(((decimal)LastDiceResult.PrimaryDice / 2));
            LastDiceResult.SecondaryDice = (int)Math.Ceiling(((decimal)LastDiceResult.SecondaryDice / 2));
            area = LastDiceResult.PrimaryDice * LastDiceResult.SecondaryDice;
        }
        if(area < 6){
            LastDiceResult.PrimaryDice =  3;
            LastDiceResult.SecondaryDice = 2; 
        }
        DraftCurrentRoom(LastDiceResult);
        CurrentRoom!.ExitsCount = 3;
        NextAction = ActionType.DungeonStarted;
        Message = "You are in the dungeon entrance";
    }

    private void RolledForRoom(DiceResult dResult)
    {
        LastDiceResult = dResult;
        if (LastDiceResult.IsDouble)
        {
            if (LastDiceResult.IsDoubleSix)
            {
                DraftCurrentRoom(LastDiceResult);
                
                NextAction = ActionType.DrawRoom;
                Message = $"You found a square room of {LastDiceResult.PrimaryDice} by {LastDiceResult.SecondaryDice}";
            }
            else
            {
                NextAction = ActionType.DoubleSizedRoom;
                Message = "Wow! It's a double size room. Roll 2D6 again!";
            }
        }
        else
        {
            if (LastDiceResult.IsOneDiceOne)
            {
                DraftCurrentRoom(LastDiceResult);
                NextAction = ActionType.RollForExits;
                Message = "You found a corridor. Roll to know how many exists.";
            }
            else
            {
                DraftCurrentRoom(LastDiceResult);
                NextAction = ActionType.DrawRoom;
                Message = $"You found a room of {LastDiceResult.PrimaryDice} by {LastDiceResult.SecondaryDice}";
            }
        }
    }

    private void FinishDoubleSizedRoom(DiceResult dResult)
    {
        if(LastDiceResult == null){
            throw new Exception("Lost the first dice result. PLease start the turn again.");
        }
        LastDiceResult.PrimaryDice += dResult.PrimaryDice;
        LastDiceResult.SecondaryDice += dResult.SecondaryDice;
        DraftCurrentRoom(LastDiceResult);
        NextAction = ActionType.DrawRoom;
        Message = $"You found this big room of {LastDiceResult.PrimaryDice} by {LastDiceResult.SecondaryDice}";
    }

    private void RollForExits(DiceResult dResult)
    {
        if(CurrentRoom == null){
            throw new Exception("Lost the info about the current room. PLease start the turn again.");
        }

        switch(dResult.PrimaryDice){
            case(1): CurrentRoom.ExitsCount = 0;
                break;
            case >=2 and <=3 : CurrentRoom.ExitsCount = 1;
                break;
            case >=5 and <=6 : CurrentRoom.ExitsCount = 2;
                break;
            default: CurrentRoom.ExitsCount = 3;
                break;
        }

        if(CurrentRoom.IsCorridor)
        {
            NextAction = ActionType.EndOfTurn;
            Message = $"You found a corridor with {CurrentRoom.ExitsCount} other exits";
        }
        else
        {
            NextAction = ActionType.Encounter;
            Message = $"There {CurrentRoom.ExitsCount} other exits in this room.";
        }
    }

    private void RollForLocks(DiceResult dResult)
    {
        if(CurrentRoom == null){
            throw new Exception("Lost the info about the current room. PLease start the turn again.");
        }

        CurrentRoom.LockRoll = dResult.PrimaryDice;
        NextAction = ActionType.Encounter;
        
        string lockMessage = dResult.PrimaryDice switch
        {
            6 => "All doors in this room are locked!",
            5 => "Reinforced doors are locked.",
            4 => "Metal doors are locked.",
            _ => "No doors are locked."
        };
        
        Message = lockMessage;
    }

    private void DraftCurrentRoom(DiceResult dResult){
        CurrentRoom!.Width = dResult.PrimaryDice;
        CurrentRoom.Height = dResult.SecondaryDice;
        CurrentRoom.IsCorridor = dResult.IsOneDiceOne;
    }

    private async Task RollRoomDefinition(int area, DiceResult dResult, Dungeon dungeon){
        LastDiceResult = dResult;
        string roomSize;
        Room room;

        (int roll, string size) = ComputeRollAndSize(area, LastDiceResult);
        roomSize = size;
        room = await d6Service!.RollRoom(roll, roomSize);
        
        // Check for unique room conflicts and re-roll if necessary
        room = await TryResolveUniqueRoomConflict(room, roomSize, area, dungeon);

        CurrentRoom!.Description = room.description;
        CurrentRoom!.Encounter = room.encounter;
        CurrentRoom!.ExitsType = ResolveDoorType(room.exits, new Random());
        CurrentRoom!.IsUnique = room.is_unique;
        CurrentRoom!.RoomType = room.room_type;
        //NextAction = ActionType.RollForExits;
        Message = $"Go to the sumary to see all the details of the room.";
    }

    /// <summary>
    /// Adds the entrance door to a room. When the room is entered through an existing exit,
    /// pass that exit's type so both sides of the doorway are the same kind of door.
    /// </summary>
    public static void SetDungeonEntranceDoor(MappedRoom currentRoom, Direction entranceWall = Direction.South, int fromRoomId = 0, string? exitType = null)
    {
        var mainDoor = new Exit();
        mainDoor.Direction = entranceWall;
        mainDoor.TargetRoomId = fromRoomId;
        mainDoor.ExitType = exitType;
        // Middle of the entrance wall: Width for North/South, Height for East/West.
        mainDoor.PositionOnWall = (int) Math.Ceiling( (double)currentRoom.GetWallLength(entranceWall)/2 );
        mainDoor.Lockable = false;
        mainDoor.IsEntrance = true;

        if(currentRoom.Exits == null)
            currentRoom.Exits = new Dictionary<Direction,Exit>();
        currentRoom.Exits.Add(entranceWall, mainDoor);
    }

    public static void AssignExits(MappedRoom currentRoom, Direction entrance, int? lockRoll = null)
    {
        Random rnd = Random.Shared;
        
        var walls = new List<Direction>(){Direction.North,Direction.East, Direction.South, Direction.West};
        walls.Remove(entrance);
        var wallsWithExits = walls.OrderBy(x => Guid.NewGuid()).Take<Direction>(currentRoom.ExitsCount);

        if(currentRoom.Exits == null)
                currentRoom.Exits = new Dictionary<Direction,Exit>();

        string doorType = ResolveDoorType(currentRoom.ExitsType, rnd);

        foreach(var wall in wallsWithExits.ToList())
        {
            var aDoor = new Exit();
            int maxPos = 0;
            //aDoor.onWall = wall;
            if(wall == Direction.East || wall == Direction.West)
            {
                maxPos =  (currentRoom.Height +1);
            }
            else
            {
                maxPos =  (currentRoom.Width +1);
            }
            aDoor.Direction = wall;
            aDoor.PositionOnWall = rnd.Next(1, maxPos);
            aDoor.Lockable = IsDoorTypeLockable(doorType);
            aDoor.IsLocked = aDoor.Lockable && IsDoorLocked(doorType, lockRoll);
            aDoor.ExitType = doorType;
            currentRoom.Exits.Add(wall, aDoor); 
        }
    }

    public static bool IsDoorTypeLockable(string? doorType)
    {
        if (string.IsNullOrWhiteSpace(doorType)) return false;
        string normalized = doorType.Trim().ToLowerInvariant();
        return normalized == "wooden" || normalized == "metal" || normalized == "reinforced";
    }

    private static bool IsDoorLocked(string doorType, int? lockRoll)
    {
        if (lockRoll == null) return false;
        if (!IsDoorTypeLockable(doorType)) return false;

        return lockRoll switch
        {
            6 => true,
            5 => doorType == "reinforced",
            4 => doorType == "metal",
            _ => false
        };
    }

    private static readonly string[] DoorTypes = new[]
    {
        "archway", "wooden", "metal", "reinforced", "curtain", "portcullis", "stone_slab"
    };

    private static string ResolveDoorType(string? exitsType, Random rnd)
    {
        if (string.IsNullOrWhiteSpace(exitsType))
        {
            return "archway";
        }

        string normalized = exitsType.Trim().ToLowerInvariant();

        if (normalized == "random")
        {
            return DoorTypes[rnd.Next(DoorTypes.Length)];
        }

        return normalized switch
        {
            "archways" or "archway" => "archway",
            "wooden doors" or "wooden" => "wooden",
            "metal doors" or "metal" => "metal",
            "reinforced doors" or "reinforced" => "reinforced",
            "curtains" or "curtain" => "curtain",
            "portcullis" or "portcullises" => "portcullis",
            "stone slab" or "stone_slab" or "stoneslab" => "stone_slab",
            _ => "archway"
        };
    }

    public static Direction GetOppositeDirection(Direction direction)
    {
        return direction switch
        {
            Direction.North => Direction.South,
            Direction.South => Direction.North,
            Direction.East => Direction.West,
            Direction.West => Direction.East,
            _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, null)
        };
    }

    /// <summary>
    /// Attempts to resolve unique room conflicts by re-rolling if needed.
    /// If a unique room has already been used on the current floor level,
    /// re-rolls the dice up to 5 attempts. If all attempts yield used-unique rooms,
    /// returns the last rolled room with a warning message.
    /// </summary>
    private async Task<Room> TryResolveUniqueRoomConflict(Room room, string roomSize, int area, Dungeon dungeon)
    {
        const int maxAttempts = 5;
        int attempts = 0;

        while (attempts < maxAttempts && room.is_unique && dungeon.HasUsedUnique(room.id, dungeon.FloorLevel))
        {
            attempts++;
            Message = $"This unique room is already on this floor. Re-rolling (attempt {attempts}/{maxAttempts})...";
            
            // Re-roll dice
            DiceResult newRoll = DiceResult.Roll2Dice(RollDie);
            (int newRollValue, _) = ComputeRollAndSize(area, newRoll);
            
            // Fetch new room with re-rolled value
            room = await d6Service!.RollRoom(newRollValue, roomSize);
        }

        // Mark unique room as used if successfully resolved
        if (room.is_unique)
        {
            dungeon.MarkUniqueUsed(room.id, dungeon.FloorLevel);
            Message = $"Unique room '{room.description}' claimed for this floor.";
        }
        else if (attempts >= maxAttempts && room.is_unique)
        {
            Message = $"Unable to find an unused unique room after {maxAttempts} re-rolls. Using '{room.description}' anyway.";
            dungeon.MarkUniqueUsed(room.id, dungeon.FloorLevel);
        }

        return room;
    }

    /// <summary>
    /// Computes the roll value and room size category based on the room area.
    /// </summary>
    /// <param name="area">The room area (width * height).</param>
    /// <param name="diceResult">The dice result to use for computation.</param>
    /// <returns>A tuple of (roll value, room size category).</returns>
    private (int roll, string size) ComputeRollAndSize(int area, DiceResult diceResult)
    {
        switch(area){
            case < 6:
                return (diceResult.PrimaryDice + diceResult.SecondaryDice, "small");
            case > 32:
                return (diceResult.PrimaryDice + diceResult.SecondaryDice, "large");
            default:
                return (int.Parse(string.Concat(diceResult.PrimaryDice.ToString(), diceResult.SecondaryDice.ToString())), "regular");
        }
    }

}

public enum ActionType
{
    StartDungeonLevel,
    RollForARoom,
    DoubleSizedRoom,
    RollForExits,
    DrawRoom,
    EndOfTurn,
    RollRoomDefinition,
    RollForLocks,
    Encounter,
    DungeonStarted
}
