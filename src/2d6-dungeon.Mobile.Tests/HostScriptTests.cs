using System.Text.RegularExpressions;
using Jint;

namespace c5m._2d6Dungeon.Mobile.Tests;

/// <summary>
/// The app's own scripts, run against a small stand-in for the browser. Only a web view shows that the
/// conditions they handle arise.
/// </summary>
public class HostScriptTests
{
    // "app" is the element Blazor renders into; "app-loading" is there until it has.
    private const string Browser = """
        var window = this, reloads = 0, timers = [], listeners = {}, storage = {}, loading = true;
        var app = { innerHTML: 'Loading...', style: '', setAttribute: function (name, value) { this[name] = value; } };
        var document = { getElementById: function (id) { return id === 'app' ? app : (loading ? {} : null); } };
        var navigator = { userAgent: 'Mozilla/5.0 (Linux; Android 12; wv) Chrome/83.0.4103.106 Safari/537.36' };
        window.sessionStorage = {
            getItem: function (key) { return key in storage ? storage[key] : null; },
            setItem: function (key, value) { storage[key] = String(value); },
            removeItem: function (key) { delete storage[key]; }
        };
        window.location = { reload: function () { reloads++; } };
        window.setTimeout = function (callback) { timers.push(callback); };
        window.addEventListener = function (type, listener, capture) {
            (listeners[type] = listeners[type] || []).push({ listener: listener, capture: capture });
        };
        function runTimers() { timers.splice(0).forEach(function (timer) { timer(); }); }
        """;

    private static string Script(string name) => MobileSources.Read("wwwroot", name);

    /// <summary>One load of the host page; the session storage of the web view outlives it.</summary>
    private static void Load(Engine page, bool blazor = true)
    {
        page.Execute($"loading = true; timers = []; window.Blazor = {(blazor ? "{}" : "undefined")};");
        page.Execute(Script("startup.js"));
    }

    private static Engine Page()
    {
        var page = new Engine();
        page.Execute(Browser);
        return page;
    }

    private static double Number(Engine page, string expression) => page.Evaluate(expression).AsNumber();

    private static string Text(Engine page, string expression) => page.Evaluate(expression).AsString();

    [Fact]
    public void A_web_view_that_cannot_run_blazor_is_told_to_update()
    {
        var page = Page();

        Load(page, blazor: false);

        var shown = Text(page, "app.innerHTML");
        Assert.Contains("update Android System WebView", shown, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("(version 83)", shown);
        // The theme loader keeps the body hidden on such a web view
        Assert.Contains("visibility: visible", Text(page, "app.style"));
        Assert.Equal(0, Number(page, "timers.length"));
    }

    // The script must be readable by the very web views it reports on.
    [Theory]
    [InlineData("startup.js")]
    [InlineData("fluentEchoes.js")]
    public void The_scripts_use_no_recent_syntax(string name)
    {
        var code = Regex.Replace(Script(name), "^\\s*//.*$", string.Empty, RegexOptions.Multiline);

        Assert.DoesNotMatch(@"=>|\blet\b|\bconst\b|\bclass\s+\w|`|\?\.|\?\?", code);
    }

    [Fact]
    public void The_first_load_takes_as_long_as_it_needs()
    {
        var page = Page();

        Load(page);

        Assert.Equal("Loading...", Text(page, "app.innerHTML"));
        Assert.Equal(0, Number(page, "timers.length"));
    }

    [Fact]
    public void A_reload_that_stays_on_loading_is_tried_again_twice_at_most()
    {
        var page = Page();
        Load(page);

        for (var load = 0; load < 5; load++)
        {
            Load(page);
            page.Execute("runTimers();");
        }

        Assert.Equal(2, Number(page, "reloads"));
    }

    [Fact]
    public void A_reload_that_renders_is_left_alone_and_the_next_stuck_one_is_retried()
    {
        var page = Page();
        Load(page);
        Load(page);
        page.Execute("runTimers();");
        Assert.Equal(1, Number(page, "reloads"));

        Load(page);
        page.Execute("loading = false; runTimers();");
        Assert.Equal(1, Number(page, "reloads"));

        Load(page);
        page.Execute("runTimers();");
        Load(page);
        page.Execute("runTimers();");
        Assert.Equal(3, Number(page, "reloads"));
    }

    /// <summary>Raises an event the way the capturing listener on the window sees it; was it stopped?</summary>
    private static bool Stopped(string type, string tag, string value, string renderedValue, bool raisedByControl = true)
    {
        var page = Page();
        page.Execute(Script("fluentEchoes.js"));
        page.Execute($$"""
            var control = { tagName: '{{tag}}', value: {{value}}, getAttribute: function () { return '{{renderedValue}}'; } };
            var inner = {};
            var stopped = false;
            listeners['{{type}}'].filter(function (l) { return l.capture === true; }).forEach(function (l) {
                l.listener({
                    target: control,
                    composedPath: function () { return [{{(raisedByControl ? "control" : "inner")}}]; },
                    stopPropagation: function () { stopped = true; }
                });
            });
            """);
        return page.Evaluate("stopped").AsBoolean();
    }

    [Theory]
    [InlineData("change", "FLUENT-NUMBER-FIELD", "'3'")]
    [InlineData("input", "FLUENT-NUMBER-FIELD", "'3'")]
    [InlineData("change", "FLUENT-SLIDER", "3")]
    public void A_control_repeating_the_value_the_app_rendered_is_not_heard(string type, string tag, string value)
    {
        Assert.True(Stopped(type, tag, value, renderedValue: "3"));
    }

    [Theory]
    [InlineData("change", "FLUENT-NUMBER-FIELD", "'2'")]
    [InlineData("input", "FLUENT-NUMBER-FIELD", "''")]
    [InlineData("change", "FLUENT-SLIDER", "4")]
    public void A_changed_value_reaches_the_app(string type, string tag, string value)
    {
        Assert.False(Stopped(type, tag, value, renderedValue: "3"));
    }

    // The field learns what is typed from the input inside it, whose events look like its own from outside.
    [Fact]
    public void What_is_typed_inside_a_number_field_is_not_stopped()
    {
        Assert.False(Stopped("input", "FLUENT-NUMBER-FIELD", "'3'", renderedValue: "3", raisedByControl: false));
    }

    [Fact]
    public void Other_controls_are_not_touched()
    {
        Assert.False(Stopped("change", "FLUENT-SELECT", "'3'", renderedValue: "3"));
    }
}
