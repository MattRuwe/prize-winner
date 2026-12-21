namespace TemplateApp.E2ETests.Fixtures;

/// <summary>Resets the stack's database through the app's Development-only test endpoint.</summary>
public static class DatabaseHelper
{
    // The reset deletes every table and re-seeds. Under six sharded stacks on one machine it has
    // been measured past 30 s, and a timeout here fails TestInitialize with a message about
    // HttpClient instead of about the test. A high ceiling costs nothing when the reset is fast.
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(180) };

    public static async Task ResetAsync()
    {
        var url = $"{TestConfig.BaseUrl}/api/test/reset-database";
        // One retry: the reset is idempotent, and one overrun on a loaded box should not fail a
        // test that has not started.
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var response = await Http.PostAsync(url, null);
                if (!response.IsSuccessStatusCode)
                {
                    throw new InvalidOperationException($"Reset failed with {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
                }
                return;
            }
            catch (HttpRequestException ex)
            {
                throw new InvalidOperationException($"Could not reach {url}. Is this worktree's stack running (./tools/worktree.sh up)? {ex.Message}", ex);
            }
            catch (TaskCanceledException) when (attempt == 1)
            {
                Console.WriteLine($"Reset timed out after {Http.Timeout.TotalSeconds:0}s; retrying once.");
            }
        }
    }
}
