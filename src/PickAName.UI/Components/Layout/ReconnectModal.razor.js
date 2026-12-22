// Plan A11, CAP-03-WARN-05. Blazor raises components-reconnect-state-changed on the dialog with id
// components-reconnect-modal. States (.NET 10): show, retrying, hide, failed, rejected, paused and
// resume-failed (pre-build review Phase 3, M2).
const modal = document.getElementById("components-reconnect-modal");
const reloadButton = document.getElementById("components-reconnect-reload");

modal.addEventListener("components-reconnect-state-changed", handleReconnectStateChanged);
reloadButton.addEventListener("click", () => location.reload());

function handleReconnectStateChanged(event) {
    switch (event.detail.state) {
        case "show":
        case "retrying":
        case "paused":
            // Disconnected, retrying or paused: WARN-05 over the page.
            open(false);
            break;
        case "failed":
        case "resume-failed":
            // Reconnecting gave up: WARN-05 with Reload, which brings the host back to the host screen
            // through the cookie, or to WARN-04 if the session ended meanwhile.
            open(true);
            document.addEventListener("visibilitychange", retryWhenVisible);
            break;
        case "rejected":
            // The server no longer knows this circuit (it restarted): reload, which lands on WARN-04.
            location.reload();
            break;
        case "hide":
            document.removeEventListener("visibilitychange", retryWhenVisible);
            if (modal.open) {
                modal.close();
            }
            break;
    }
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
        // Still unreachable: stay on WARN-05 with Reload.
        document.addEventListener("visibilitychange", retryWhenVisible);
    }
}
