namespace c5m._2d6Dungeon.Game;

/// <summary>
/// Outcome of waiting for a patrol at a locked door.
/// </summary>
/// <param name="UsedRation">True when a ration was eaten to rest.</param>
/// <param name="Healed">Health Points actually recovered (0 when no ration was used).</param>
/// <param name="Damage">Health Points lost from waiting without a ration (0 when a ration was used).</param>
public record PatrolWaitResult(bool UsedRation, int Healed, int Damage);
