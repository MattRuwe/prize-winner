using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using TemplateApp.Core.Data;

namespace TemplateApp.Tests.Architecture;

/// <summary>
/// The application's full design-time model, as SQL Server would build it. Never connects. The
/// runtime model drops annotations such as precision, so guards read this one.
/// </summary>
internal static class ModelInspection
{
    public static IModel DesignTimeModel<TContext>(Func<DbContextOptions<AppDbContext>, TContext> create) where TContext : DbContext
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=(guard-test);Database=none")
            .Options;
        using var db = create(options);
        return db.GetService<IDesignTimeModel>().Model;
    }

    public static IModel AppModel() => DesignTimeModel(options => new AppDbContext(options));
}
