using Amazon.SimpleNotificationService;
using Amazon.SimpleNotificationService.Model;

namespace WMBank.Api.Services;

public interface IDecisionEvents
{
    Task PublishAsync();
}

public sealed class DisabledDecisionEvents : IDecisionEvents
{
    public Task PublishAsync() => Task.CompletedTask;
}

public sealed class SnsDecisionEvents(Func<IAmazonSimpleNotificationService> client,
    IConfiguration config, ILogger<SnsDecisionEvents> logger) : IDecisionEvents
{
    public async Task PublishAsync()
    {
        // This is a best-effort signal after commit. Accept no customer or application data.
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await client().PublishAsync(new PublishRequest
            {
                TopicArn = config["SNS:TopicArn"],
                Message = """{"event":"application.decision.recorded","version":1}"""
            }, timeout.Token).WaitAsync(timeout.Token);
        }
        catch (Exception)
        {
            logger.LogWarning("Operational SNS signal failed after commit. Customer inbox remains authoritative.");
        }
    }
}
