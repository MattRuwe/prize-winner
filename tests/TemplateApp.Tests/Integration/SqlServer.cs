using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

namespace TemplateApp.Tests.Integration;

/// <summary>
/// One throwaway SQL Server container for the whole test run, started by the first integration test
/// that needs it. Each test class takes its own database on it, so classes never share rows.
/// Needs only Docker; no Aspire stack is touched.
/// </summary>
[TestClass]
public static class SqlServer
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static MsSqlContainer? _container;

    /// <summary>A connection string to a new, empty database named for <paramref name="owner"/>.</summary>
    public static async Task<string> NewDatabaseAsync(string owner)
    {
        await Gate.WaitAsync();
        try
        {
            if (_container is null)
            {
                var container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
                await container.StartAsync();
                _container = container;
            }
        }
        finally
        {
            Gate.Release();
        }

        var builder = new SqlConnectionStringBuilder(_container.GetConnectionString())
        {
            InitialCatalog = $"{owner}_{Guid.NewGuid():N}"[..Math.Min(100, owner.Length + 33)],
        };
        return builder.ConnectionString;
    }

    [AssemblyCleanup]
    public static async Task StopAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }
}
