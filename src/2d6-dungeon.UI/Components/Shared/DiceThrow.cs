using Microsoft.JSInterop;

namespace c5m._2d6Dungeon.UI.Components.Shared;

/// <summary>An edge of the visible window.</summary>
public enum WindowEdge { Left, Top, Right, Bottom }

/// <summary>A die to throw.</summary>
/// <param name="ElementId">Id of the image where the die lands, see <see cref="Dice.DiceId"/>.</param>
/// <param name="Color">Color of the die.</param>
/// <param name="Face">Value the die shows when it lands. The Throw never decides it.</param>
public record ThrownDie(string ElementId, Dice.DiceColor Color, int Face);

/// <summary>How a screen wants its dice thrown. The defaults suit most screens.</summary>
public record DiceThrowOptions
{
    /// <summary>Edge the dice enter from, starting outside the window. Null picks the bottom or the right one at random.</summary>
    public WindowEdge? StartEdge { get; init; }

    /// <summary>
    /// Edges every die bounces off, in order. When empty, each die bounces off a random one:
    /// a die always touches at least one edge.
    /// </summary>
    public IReadOnlyList<WindowEdge> Bounces { get; init; } = [];

    /// <summary>Time from the start of the Throw until the last die has landed.</summary>
    public int DurationMs { get; init; } = 1200;

    /// <summary>Delay between one die leaving and the next.</summary>
    public int StaggerMs { get; init; } = 100;

    /// <summary>Sound played once per Throw, null for a silent one.</summary>
    public string? SoundUrl { get; init; } = "_content/2d6-dungeon.UI/sounds/dice-throw.wav";
}

/// <summary>
/// Calls to wwwroot/scripts/diceThrow.js. Screens use the <see cref="ThrownDice"/> component instead.
/// The owner identifies who started a Throw, so that one component never removes the dice of another.
/// </summary>
public static class DiceThrow
{
    /// <returns>True when the dice have landed, false when the Throw was cancelled.</returns>
    public static ValueTask<bool> StartAsync(IJSRuntime js, string owner, DiceThrowOptions options, IEnumerable<ThrownDie> dice) =>
        js.InvokeAsync<bool>("diceThrow.start",
            owner,
            dice.Select(die => new { die.ElementId, Color = die.Color.ToString(), die.Face }),
            new
            {
                StartEdge = options.StartEdge?.ToString(),
                Bounces = options.Bounces.Select(edge => edge.ToString()),
                options.DurationMs,
                options.StaggerMs,
                options.SoundUrl
            });

    public static ValueTask ClearAsync(IJSRuntime js, string owner) => js.InvokeVoidAsync("diceThrow.clear", owner);

    public static ValueTask CancelAsync(IJSRuntime js, string owner) => js.InvokeVoidAsync("diceThrow.cancel", owner);
}
