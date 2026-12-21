namespace TemplateApp.Core.Data;

/// <summary>
/// CAP-03-BR-03: a record that belongs to exactly one tenant. Implementing this is all an entity
/// needs: <see cref="AppDbContext"/> gives every implementer a query filter for the current tenant
/// and stamps the tenant on insert. <c>TenantEntityRegistrationTests</c> fails the build for any
/// entity with a <c>TenantId</c> that does not implement it.
/// </summary>
public interface ITenantScoped
{
    int TenantId { get; set; }
}

/// <summary>
/// Which tenant the current operation acts for. Null means nobody has said, and then tenant-scoped
/// queries return nothing and tenant-scoped inserts throw (CAP-03-BR-04): failing closed is the
/// only safe default for an isolation boundary.
/// </summary>
public interface ITenantContext
{
    int? TenantId { get; }
}

/// <summary>The scoped, settable <see cref="ITenantContext"/> the web app fills from the sign-in.</summary>
public sealed class TenantContext : ITenantContext
{
    public int? TenantId { get; private set; }

    public void Set(int tenantId) => TenantId = tenantId;
}
