namespace TemplateApp.Core.Entities;

/// <summary>CAP-03-BR-01: one organization using the application. Its data is visible only to its own people.</summary>
public class Tenant
{
    public int Id { get; set; }

    /// <summary>CAP-03-BR-07: unique across the platform.</summary>
    public string Name { get; set; } = string.Empty;

    public DateTime CreatedUtc { get; set; }
}
