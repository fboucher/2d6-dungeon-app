// Runs right after blazor.webview.js, which the app then starts. It handles the two ways the page can
// stay on "Loading..." for ever. Keep this file in old JavaScript (no let, arrows or template strings):
// it has to run on the web views that cannot run the app.
(function () {
    var app = document.getElementById('app');

    // An outdated Android System WebView cannot parse blazor.webview.js, so Blazor never appears.
    // Say what to do instead.
    if (!window.Blazor) {
        var found = /Chrome\/(\d+)/.exec(navigator.userAgent);
        // "visibility": the theme loader hides the body until a web component starts, and none will here
        app.setAttribute('style', 'visibility: visible; box-sizing: border-box; min-height: 100vh; padding: 32px; ' +
            'font: 20px/1.5 sans-serif; color: #231c16; background: #efe6d2;');
        app.innerHTML =
            '<h1>Please update Android System WebView</h1>' +
            '<p>2D6 Dungeon cannot run on the web view installed on this device' +
            (found ? ' (version ' + found[1] + ')' : '') + '.</p>' +
            '<p>Connect to the internet, update <b>Android System WebView</b> and <b>Chrome</b> in the Play Store, ' +
            'then close the app and open it again. Your saved games are not affected.</p>';
        return;
    }

    // A reload of the page (the "Reload" link of the error bar) can fail: while attaching the new page,
    // BlazorWebView disposes the old one, and a Fluent component that then calls its script throws,
    // so the new page is never rendered. Loading once more works, because the old page is gone by then.
    // The first load of the web view cannot fail this way and is left to take as long as it needs.
    var storage = window.sessionStorage;
    if (!storage.getItem('d6-loaded')) {
        storage.setItem('d6-loaded', 'yes');
        return;
    }

    window.setTimeout(function () {
        var retries = Number(storage.getItem('d6-retries') || 0);
        if (!document.getElementById('app-loading')) {
            storage.removeItem('d6-retries');
        } else if (retries < 2) {
            storage.setItem('d6-retries', String(retries + 1));
            window.location.reload();
        }
    }, 5000);
})();
