using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TemplateApp.Core.Data;

/// <summary>
/// Lets `dotnet ef migrations add` build the model without starting the web app. It never connects:
/// adding a migration only needs the model. Applying one happens at web app startup.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=(design-time);Database=TemplateApp;Trusted_Connection=True")
            .Options;
        return new AppDbContext(options);
    }
}
