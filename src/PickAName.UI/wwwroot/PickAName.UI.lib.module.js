// Blazor JavaScript initializer for the app (it is found by its name, {assembly}.lib.module.js).
//
// CAP-04 plan A16 (CAP-04-BR-13, AC-04-27): the entry form, and the home page's join-code form
// (CAP-04-BR-17, AC-04-43; join-code plan A6), submit through a custom event, joinsubmit, whose arguments
// carry the field's value as it is in the browser when the form is submitted. A name or code typed or edited while the circuit was down never reached the server as a change,
// so the server must not rely on the bound value. The field is found by its data-join-name marker,
// which sits on the <input> itself. Registered in afterWebStarted, before any interactive component
// renders.
export function afterWebStarted(blazor) {
    blazor.registerCustomEventType('joinsubmit', {
        browserEventName: 'submit',
        createEventArgs: event => {
            const input = event.target.querySelector('input[data-join-name]');
            return { name: input ? input.value : null };
        }
    });
}

// Neither form must ever be submitted by the browser itself. Blazor's @onjoinsubmit:preventDefault
// stops it only while the circuit is connected: with the connection down Blazor drops the event before
// it prevents the default, the browser posts the form as a GET to the same address, and the reload
// loses what was typed (CAP-04-BR-13, BR-17). So every submit of a form marked data-join-form is
// stopped here, in the capture phase, whatever the connection; Blazor still receives the event.
document.addEventListener('submit', event => {
    if (event.target instanceof HTMLFormElement && event.target.hasAttribute('data-join-form')) {
        event.preventDefault();
    }
}, true);

// Copy link on the host screen (CAP-03-UC-06, BR-17; join-code plan A9; JoinInstructions.razor). It runs
// here because Safari allows a clipboard write only inside the press itself; a round trip to the server
// is too late. The outcome is data-copy-state on the control: "copied" for 4 seconds, with CAP-03-WARN-06
// written into its status element, or "failed", which shows CAP-03-WARN-07 (app.css) until the host
// closes it with its Close button or Escape.
const copiedForMs = 4000;
const copiedTimers = new WeakMap();

document.addEventListener('click', event => {
    if (!(event.target instanceof Element)) {
        return;
    }

    const button = event.target.closest('[data-copy-link]');
    if (button) {
        copyLink(button);
        return;
    }

    const close = event.target.closest('[data-copy-close]');
    if (close) {
        closeCopyFailed(close.closest('[data-copy-control]'));
    }
});

// Escape, heard at the document, so it works wherever the focus is. One press closes one thing: the
// copy-failed message first, then the Manage people panel's remove box, then the panel (CAP-06-BR-11,
// AC-06-28; manage-entrants plan A10). The panel's part presses the button marked data-escape, so the server
// does what it does for a click. A dialog over the page (End session, the reconnect notice) has Escape to
// itself, a held key counts once, and an Escape that ends an input method's composition isn't ours.
document.addEventListener('keydown', event => {
    if (event.key !== 'Escape') {
        return;
    }

    const failed = document.querySelectorAll('[data-copy-state="failed"]');
    if (failed.length > 0) {
        failed.forEach(closeCopyFailed);
        return;
    }

    if (event.repeat || event.isComposing || document.querySelector('.mud-dialog, dialog[open]')) {
        return;
    }

    const close = document.querySelector('[data-escape="box"]') ?? document.querySelector('[data-escape="panel"]');
    close?.click();
});

async function copyLink(button) {
    const control = button.closest('[data-copy-control]');
    const status = control.querySelector('[data-copied-text]');
    clearTimeout(copiedTimers.get(control));
    status.textContent = '';

    try {
        // No navigator.clipboard at all (an insecure page, an old browser) lands in the catch too.
        await navigator.clipboard.writeText(button.dataset.copyLink);
    } catch (error) {
        console.info('Copy link refused by the browser', error);
        control.dataset.copyState = 'failed';
        control.querySelector('textarea').select();
        return;
    }

    control.dataset.copyState = 'copied';
    status.textContent = status.dataset.copiedText;
    copiedTimers.set(control, setTimeout(() => {
        status.textContent = '';
        delete control.dataset.copyState;
    }, copiedForMs));
}

function closeCopyFailed(control) {
    delete control.dataset.copyState;
    control.querySelector('[data-copy-link]').focus();
}
