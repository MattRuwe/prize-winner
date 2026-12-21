using Microsoft.Azure.Functions.Worker;

namespace TemplateApp.Functions.Functions;

/// <summary>
/// Example queue trigger. Replace it with real work; keep the shape:
/// <list type="bullet">
///   <item><description>Its own named connection (<c>WorkItemsStorage</c>), so each queue can move to
///   another storage account alone, and a misconfigured one cannot silence the rest.</description></item>
///   <item><description>The queue name is a host-resolved placeholder with its default in the Dockerfile.</description></item>
///   <item><description>Processing is idempotent: a message is delivered at least once, and after
///   five failures it goes to the poison queue (host.json).</description></item>
/// </list>
/// </summary>
public sealed class WorkItemProcessor(ILogger<WorkItemProcessor> logger)
{
    [Function(nameof(WorkItemProcessor))]
    public void Run([QueueTrigger("%WorkItems:QueueName%", Connection = "WorkItemsStorage")] string message)
    {
        logger.LogInformation("Processing work item of {Length} characters", message.Length);
    }
}
