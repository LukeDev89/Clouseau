// Infinite scroll of the wall: asks .NET for the next page when the sentinel gets near the viewport.
export function observe(element, dotnet) {
    const observer = new IntersectionObserver(entries => {
        if (entries.some(e => e.isIntersecting)) {
            dotnet.invokeMethodAsync('LoadMoreAsync');
        }
    }, { rootMargin: '400px 0px' });
    observer.observe(element);
    return { dispose: () => observer.disconnect() };
}

export function scrollToPost(id) {
    const el = document.getElementById('post-' + id);
    if (el) {
        el.scrollIntoView({ behavior: 'smooth', block: 'start' });
    }
}
