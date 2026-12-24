using Microsoft.AspNetCore.Components;

namespace PickAName.UI.Components.Sessions;

/// <summary>
/// The submit of the entry form (CAP-04 plan A16; CAP-04-BR-13, UC-01 4.exc.6) and of the home page's
/// join-code form (CAP-04-BR-17; join-code plan A6), where the field holds a code. Registered in the browser by
/// <c>wwwroot/PickAName.UI.lib.module.js</c> over the form's <c>submit</c> event; its <see cref="Name"/>
/// is the marked field's value read in the browser at the moment of the submit, so a name or code typed or
/// edited while the circuit was down (no change event reached the server) is the one entered.
/// </summary>
public sealed class JoinSubmitEventArgs : EventArgs
{
    /// <summary>The field's current value, or null when the browser found no field marked <c>data-join-name</c>.</summary>
    public string? Name { get; set; }

    /// <summary>
    /// The name the form hands to <c>TryEnter</c> (plan A16), or the code to <c>JoinByCode</c>: what the browser read at the submit, not
    /// the bound value, which can be stale after a disconnect. Only when the browser sent no value does
    /// the bound one stand in. An empty field is sent as empty and refused with CAP-04-WARN-01 (a code: WARN-07).
    /// </summary>
    public static string? NameToEnter(JoinSubmitEventArgs? submitted, string? boundValue) =>
        submitted?.Name ?? boundValue;
}

/// <summary>
/// Makes <c>@onjoinsubmit</c> available to Razor (plan A16). The Razor compiler finds event handler
/// attributes only on a public class named <c>EventHandlers</c>; under any other name the directive
/// compiles as a plain attribute and the browser fails the render batch.
/// </summary>
[EventHandler("onjoinsubmit", typeof(JoinSubmitEventArgs), enableStopPropagation: true, enablePreventDefault: true)]
public static class EventHandlers
{
}
