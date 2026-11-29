// Fluent number fields and sliders raise "change" (number fields also "input") when the app sets their
// value. In BlazorWebView the app can answer before the control has settled, so an old and a new value
// then chase each other for ever: after one edit of a creature's HP, or one drag of a slider, the control
// flips between two values and a processor core stays busy.
// An event whose value is the one the app has just rendered tells the app nothing, so it stops here,
// before Blazor sees it. Typing, dragging and the steppers change the value, not the "value" attribute.
(function () {
    var echoing = ['FLUENT-NUMBER-FIELD', 'FLUENT-SLIDER'];

    function dropEcho(event) {
        var control = event.target;
        // Only what the control raises itself. The events of the input inside a number field pass the
        // same way (retargeted to the field) and the field needs them to follow what is typed.
        if (control && echoing.indexOf(control.tagName) >= 0 && event.composedPath()[0] === control &&
            String(control.value) === control.getAttribute('value')) {
            event.stopPropagation();
        }
    }

    window.addEventListener('input', dropEcho, true);
    window.addEventListener('change', dropEcho, true);
})();
