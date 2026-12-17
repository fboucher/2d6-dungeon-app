# Exploring a room

The main loop of play: on the Dungeon Map tab, the player picks a door of the current room. Code: `PlayBoard.PickADoor` (UI), the dialogs in `Components/Dialogues`, and `GameTurn` (Core) for the dice rules.

## Picking a door

```mermaid
flowchart TD
    start(["Player clicks Pick a door"]) --> editing{"Editing a room?"}
    editing -->|"yes, stop editing fails"| stop(["Nothing happens"])
    editing -->|"no, or stopped"| select["SelectDoorDialog<br/>choose a direction"]
    select -->|"cancelled"| stop
    select --> locked{"Door locked?"}

    locked -->|"yes"| resolve["ResolveLockedDoorDialog<br/>open the lock, or force it"]
    resolve --> save1["Save adventure, redraw map"]
    save1 --> combat{"Combat started?"}
    combat -->|"yes"| combatTab(["Switch to the Combat tab"])
    combat -->|"no"| done(["Back to the map"])

    locked -->|"no"| target{"Where does the door lead?"}
    target -->|"a room already visited"| move["Dungeon.ChangeRoom<br/>journal entry, redraw"] --> done
    target -->|"the exit (-1)"| leave(["Message: leaving the dungeon<br/>(not handled yet)"])
    target -->|"unexplored"| wizard["NewRoomDialog<br/>New Room wizard, below"]
    wizard -->|"cancelled"| done
    wizard -->|"finished"| add["AddRoomToDungeon<br/>link the exit, Dungeon.AddRoom, ChangeRoom,<br/>journal entry"]
    add --> save2["Save adventure, redraw map"] --> encounter(["Proceed with the encounter"])
```

## The New Room wizard

The wizard has five steps: Dimensions, Exits, Description, Locks and Summary. Each roll goes through `GameTurn.ContinueTurn`, which updates the room and the message shown to the player. The player cannot leave Dimensions until the room has its size; after that, the steps can be visited in any order and Finish only needs the size. The diagram shows the rolls a room needs.

```mermaid
stateDiagram-v2
    direction LR
    [*] --> Dimensions

    state "Dimensions (2D6)" as Dimensions
    state "Second roll (2D6)" as Double
    state "Exits (1D6)" as Exits
    state "Description (2D6)" as Description
    state "Locks (1D6)" as Locks
    state "Summary" as Summary

    Dimensions --> Double : a double other than 6-6
    Double --> Exits : both rolls added
    Dimensions --> Exits : any other roll

    Exits --> Summary : corridor (1-1)
    Exits --> Description : room

    Description --> Locks : has exits and the door type<br/>is wooden, metal or reinforced
    Description --> Summary : no exits, or a door type<br/>that cannot be locked

    Locks --> Summary
    Summary --> [*] : Finish
```

What each roll decides (from `GameTurn`):

| Step | Dice | Result |
|---|---|---|
| Dimensions | 2D6 | Width × height. 1-1 is a corridor. A double (except 6-6) adds a second 2D6 roll to both sides. |
| Exits | 1D6 | 1 → 0 exits, 2-3 → 1, 4 → 3, 5-6 → 2. |
| Description | 2D6 | `ID6Service.RollRoom(roll, size)` picks the room from the content tables, re-rolling a unique room already used on this level. Sets description, encounter, room type and door type. |
| Locks | 1D6 | 4: metal doors locked, 5: reinforced doors locked, 6: every wooden, metal or reinforced door locked, else none. |

A new dungeon level starts differently: `Dungeon.StartDungeonLevel` builds the entrance room from one 2D6 roll (both sides halved when the area is over 12, 3 × 2 when it is under 6) with three exits.
