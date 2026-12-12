using Microsoft.JSInterop;

namespace c5m._2d6Dungeon.web.Components.Shared;

/// <summary>A corner of the visible window.</summary>
public enum WindowCorner { TopLeft, TopRight, BottomLeft, BottomRight }

/// <summary>An edge of the visible window that a thrown die can bounce off.</summary>
public enum WindowEdge { Left, Top, Right, Bottom }

/// <summary>A die to throw.</summary>
/// <param name="ElementId">Id of the image where the die lands, see <see cref="Dice.DiceId"/>.</param>
/// <param name="Color">Color of the die.</param>
/// <param name="Face">Value the die shows when it lands. The Throw never decides it.</param>
/// <param name="Bounces">Window edges the die bounces off, in order. None means a straight flight.</param>
public record ThrownDie(string ElementId, Dice.DiceColor Color, int Face, params WindowEdge[] Bounces);

public record DiceThrowOptions
{
    public WindowCorner StartCorner { get; init; } = WindowCorner.BottomRight;

    /// <summary>Time from the start of the Throw until the last die has landed.</summary>
    public int DurationMs { get; init; } = 1200;

    /// <summary>Delay between one die leaving and the next.</summary>
    public int StaggerMs { get; init; } = 100;

    /// <summary>Sound played once per Throw, null for a silent one.</summary>
    public string? SoundUrl { get; init; } = "sounds/dice-throw.wav";
}

/// <summary>
/// Presents a Roll as dice thrown across the window (see wwwroot/scripts/diceThrow.js).
/// Keep the landing dice hidden (<see cref="Dice.Hidden"/>) while <see cref="StartAsync"/> runs,
/// show them, then call <see cref="ClearAsync"/> to remove the dice that flew in.
/// </summary>
public static class DiceThrow
{
    /// <returns>True when the dice have landed, false when the Throw was cancelled.</returns>
    public static ValueTask<bool> StartAsync(IJSRuntime js, DiceThrowOptions options, params ThrownDie[] dice) =>
        js.InvokeAsync<bool>("diceThrow.start",
            dice.Select(die => new
            {
                die.ElementId,
                Color = die.Color.ToString(),
                die.Face,
                Bounces = die.Bounces.Select(edge => edge.ToString())
            }),
            new
            {
                StartCorner = options.StartCorner.ToString(),
                options.DurationMs,
                options.StaggerMs,
                options.SoundUrl
            });

    public static ValueTask ClearAsync(IJSRuntime js) => js.InvokeVoidAsync("diceThrow.clear");

    public static ValueTask CancelAsync(IJSRuntime js) => js.InvokeVoidAsync("diceThrow.cancel");
}
