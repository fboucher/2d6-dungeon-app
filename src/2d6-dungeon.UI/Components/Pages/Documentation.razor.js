// .body-content is the scroll container of the layouts; the window itself does not scroll.
export function scrollContentToTop() {
    const content = document.querySelector('.body-content');
    if (content) {
        content.scrollTop = 0;
    }
}
