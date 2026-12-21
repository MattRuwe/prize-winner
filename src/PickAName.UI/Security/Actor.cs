using System.Security.Claims;
using PickAName.Core.Telemetry;
using PickAName.Shared.Constants;

namespace PickAName.UI.Security;

public static class Actor
{
    /// <summary>The actor for a <see cref="UserActivity"/> event, read from the sign-in's claims.</summary>
    public static ActivityActor From(ClaimsPrincipal? user)
    {
        if (user?.Identity?.IsAuthenticated != true)
        {
            return ActivityActor.Anonymous;
        }

        var roles = user.FindAll(ClaimTypes.Role).Select(c => c.Value).Order(StringComparer.Ordinal);
        return new ActivityActor(user.FindFirstValue(ClaimTypes.NameIdentifier), string.Join(",", roles))
        {
        };
    }
}
