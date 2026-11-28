using System.Reflection;

namespace c5m._2d6Dungeon.UI;

/// <summary>
/// Host assemblies that hold pages of their own. Each host registers one; it is a service because
/// assemblies cannot be passed as a parameter to an interactive Routes component.
/// </summary>
public sealed record RouteAssemblies(IReadOnlyList<Assembly> Additional);
