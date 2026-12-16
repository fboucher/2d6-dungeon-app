# 2D6 Dungeon Service - Testing Guide

## Overview

This test project (`2d6-dungeon-service.Tests`) uses xUnit to verify core game logic with a focus on deterministic, isolated unit tests.

## Testing Patterns

### 1. Injecting Dice (per call or per GameTurn)

**Problem**: Dice rolls are random, making tests non-deterministic.

**Solution**: Give your own die (a `Func<int>`) to the call or the object under test. Without one, both
use the real die, `DiceResult.DefaultRollDie`.

```csharp
// One call
var result = DiceResult.Roll2Dice(() => 6);   // also Roll1Dice(die)

// The re-rolls made inside GameTurn
var rolls = 0;
var gameTurn = new GameTurn
{
    d6Service = mockService,
    RollDie = () => ++rolls == 1 ? 5 : 2
};
```

**Important**: Do not add a static or otherwise shared die. xUnit runs test classes in parallel, so one
test would change another's rolls ([#302](https://github.com/fboucher/2d6-dungeon-app/issues/302)).
Nothing needs resetting.

### 2. Dependency Injection via Interfaces (ID6Service)

**Problem**: GameTurn depends on D6Service, which queries the database. Tests need to isolate logic.

**Solution**: GameTurn uses `ID6Service?` interface, allowing tests to inject `MockD6Service`.

```csharp
var mockService = new MockD6Service();
mockService.RollRoomFunc = (roll, size) => Task.FromResult(new Room { id = 42 });

var gameTurn = new GameTurn { d6Service = mockService };
var result = await gameTurn.ContinueTurn(diceResult, dungeon);
```

### 3. Extending MockD6Service

When adding tests that require new D6Service functionality:

1. Add the method signature to `MockD6Service` (remove `throw new NotImplementedException()`)
2. Add a configurable `Func<...>` property (like `RollRoomFunc`)
3. Update the docstring explaining when to extend this mock

```csharp
// Example: Adding support for GetWeapons
public Func<Task<WeaponList>>? GetWeaponsFunc { get; set; }

public Task<WeaponList> GetWeapons()
{
    if (GetWeaponsFunc != null) return GetWeaponsFunc();
    return Task.FromResult(new WeaponList { /* defaults */ });
}
```

## Test Organization

| Class | Purpose | Key Patterns |
|-------|---------|--------------|
| **DiceResultTests** | Dice rolling classification | Die passed to each call |
| **AdventurerTests** | Character initialization | Constructor overloads, serialization roundtrips |
| **DungeonTests** | Room generation logic | Area threshold calculations |
| **GameTurnTests** | Game state machine | ID6Service mocking, deterministic re-roll scenarios |
| **AdventureTests** | Room naming and journal formatting | Precedence rules, formatting assertions |

## Best Practices

✅ **DO:**
- Keep mocks and dice local to the test that uses them
- Name tests descriptively: `Method_Scenario_ExpectedBehavior`
- Use Arrange-Act-Assert pattern
- Test edge cases (area boundaries, re-roll limits)
- Document why NotImplementedExceptions exist in MockD6Service

❌ **DON'T:**
- Share mutable static state between tests
- Test multiple scenarios in one test
- Disable xUnit parallelization to hide a race
- Hard-code magic numbers—add explanatory comments

## Running Tests

```bash
# From src/ directory
dotnet test

# Run specific test file
dotnet test --filter "ClassName=GameTurnTests"

# Run with verbose output
dotnet test --verbosity normal
```

## Game Content Tests

Saves store content IDs, so rows in `database/scripts/2-data.sql` are append-only. When you append a row,
add its line to `Snapshots/content-ids.txt` (the failing `ContentIdSnapshotTests` message gives the line).

`SqlContentReader` accepts only the SQL the file uses. A content change that needs more must extend the
reader in the same pull request.

### MySQL parity

`2d6-dungeon.Storage.Sql.ParityTests` compares the reader with MySQL 8.0. It is not part of the solution
because it needs a server; the `Content parity` workflow runs it. To run it locally, from the repository
root, in a POSIX shell:

```sh
docker run -d --name d6-parity -e MYSQL_ROOT_PASSWORD=parity -p 127.0.0.1:33306:3306 mysql:8.0
# wait until this succeeds
docker exec d6-parity mysqladmin ping -h 127.0.0.1 -uroot -pparity
cat database/scripts/1-schema.sql database/scripts/2-data.sql | docker exec -i -e MYSQL_PWD=parity d6-parity mysql -uroot
D6_PARITY_MYSQL="Server=127.0.0.1;Port=33306;User ID=root;Password=parity" \
  dotnet test src/2d6-dungeon.Storage.Sql.ParityTests/2d6-dungeon.Storage.Sql.ParityTests.csproj
docker rm -f -v d6-parity
```

Load the scripts into an empty server only: running `2-data.sql` again duplicates rows.

## Common Issues

### Tests Fail Intermittently
**Cause**: Tests running in parallel share mutable state.  
**Fix**: Move the state into the instance or call under test (see Injecting Dice).

### "Cannot modify sealed class" errors
**Cause**: Trying to mock non-virtual methods or sealed classes.  
**Fix**: Use dependency injection (ID6Service pattern) instead.

### MockD6Service Throws NotImplementedException
**Cause**: Test is calling a method that hasn't been implemented in the mock.  
**Fix**: Add the method to MockD6Service, or reconsider if the test should use a different approach.

## Adding New Tests

When adding a new test class:

1. Add XML documentation explaining what it tests
2. Follow the naming convention: `ClassName + Tests`
3. Pass dice in; do not add shared static state
4. Add the class to the TestCases section in this README

## Future Enhancements

- [ ] Add integration tests for D6Service with test database
- [ ] Add property-based tests using FsCheck for game mechanics
