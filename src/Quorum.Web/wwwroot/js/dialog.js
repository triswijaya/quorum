// Native <dialog> needs showModal() for focus trapping, Escape and the backdrop; Blazor has no API for it.
window.quorumDialog = {
    open: dialog => dialog.showModal(),
    close: dialog => dialog.close(),
};

// Scrolls to a section of the page and moves keyboard focus there.
window.quorumScrollTo = id => {
    const element = document.getElementById(id);
    element?.scrollIntoView({ behavior: 'smooth', block: 'start' });
    element?.focus({ preventScroll: true });
};
