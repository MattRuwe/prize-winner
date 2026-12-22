namespace PickAName.E2ETests.Fixtures;

/// <summary>
/// Puts the stack back to its starting state through the app's Development-only test endpoint
/// (PR-TEST-14). Nothing is stored, so the reset clears the live sessions held in memory.
/// </summary>
public static class StackReset
{
    // Under six sharded stacks on one machine a request can wait a while, and a timeout here fails
    // TestInitialize with a message about HttpClient instead of about the test.
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60) };

    public static async Task ResetAsync()
    {
        var url = $"{TestConfig.BaseUrl}/api/test/reset-sessions";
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
