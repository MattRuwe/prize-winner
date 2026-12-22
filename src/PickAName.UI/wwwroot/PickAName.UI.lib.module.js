// Blazor JavaScript initializer for the app (it is found by its name, {assembly}.lib.module.js).
//
// CAP-04 plan A16 (CAP-04-BR-13, AC-04-27): the entry form submits through a custom event,
// joinsubmit, whose arguments carry the name field's value as it is in the browser when the form is
// submitted. A name typed or edited while the circuit was down never reached the server as a change,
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

// The entry form must never be submitted by the browser itself. Blazor's @onjoinsubmit:preventDefault
// stops it only while the circuit is connected: with the connection down Blazor drops the event before
// it prevents the default, the browser posts the form as a GET to the same address, and the reload
// loses what was typed (CAP-04-BR-13). So every submit of a form marked data-join-form is stopped
// here, in the capture phase, whatever the connection; Blazor still receives the event.
document.addEventListener('submit', event => {
    if (event.target instanceof HTMLFormElement && event.target.hasAttribute('data-join-form')) {
        event.preventDefault();
    }
}, true);
