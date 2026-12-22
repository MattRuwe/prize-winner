// Plan A11, CAP-03-WARN-05 and CAP-04-WARN-06. Blazor raises components-reconnect-state-changed on the
// dialog with id components-reconnect-modal. States (.NET 10): show, retrying, hide, failed, rejected,
// paused and resume-failed (pre-build review Phase 3, M2).
//
// CAP-04 plan A16: it also keeps document.body.dataset.connection current: "down" while disconnected,
// retrying or paused, "failed" once reconnecting has given up, and "up" otherwise. While the page holds
// an element marked data-offline-inline (the entry form), the down states show their message inline
// beside the control (app.css) instead of in this dialog; the failed states still open the dialog,
// with Reload.
const modal = document.getElementById("components-reconnect-modal");
const reloadButton = document.getElementById("components-reconnect-reload");

modal.addEventListener("components-reconnect-state-changed", handleReconnectStateChanged);
reloadButton.addEventListener("click", () => location.reload());

function handleReconnectStateChanged(event) {
    switch (event.detail.state) {
        case "show":
        case "retrying":
        case "paused":
            // Disconnected, retrying or paused: WARN-05 (WARN-06) over the page, or inline on the entry form.
            setConnection("down");
            if (!document.querySelector("[data-offline-inline]")) {
                open(false);
            }
            break;
        case "failed":
        case "resume-failed":
            // Reconnecting gave up: the message with Reload, which brings the page back through the cookie
            // (the host screen, or the entrant's entry), or to WARN-04 if the session ended meanwhile.
            setConnection("failed");
            open(true);
            document.addEventListener("visibilitychange", retryWhenVisible);
            break;
        case "rejected":
            // The server no longer knows this circuit (it restarted, or evicted it): reload, which lands
            // on WARN-04 or, for a phone, back on its entry.
            location.reload();
            break;
        case "hide":
            setConnection("up");
            document.removeEventListener("visibilitychange", retryWhenVisible);
            if (modal.open) {
                modal.close();
            }
            break;
    }
}

function setConnection(state) {
    document.body.dataset.connection = state;
}

function open(failed) {
    modal.dataset.failed = failed ? "true" : "false";
    if (!modal.open) {
        modal.showModal();
    }
}

async function retryWhenVisible() {
    if (document.visibilityState !== "visible") {
        return;
    }

    document.removeEventListener("visibilitychange", retryWhenVisible);
    try {
        const reconnected = await Blazor.reconnect();
        if (!reconnected) {
            const resumed = await Blazor.resumeCircuit();
            if (!resumed) {
                location.reload();
            }
        }
    } catch {
        // Still unreachable: stay on the message with Reload.
        document.addEventListener("visibilitychange", retryWhenVisible);
    }
}
