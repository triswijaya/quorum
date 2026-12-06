// Native <dialog> needs showModal() for focus trapping, Escape and the backdrop; Blazor has no API for it.
window.quorumDialog = {
    open: dialog => dialog.showModal(),
    close: dialog => dialog.close(),
};
