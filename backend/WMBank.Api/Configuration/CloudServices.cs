using Amazon;
using Amazon.S3;
using Amazon.SimpleNotificationService;
using WMBank.Api.Interfaces;
using WMBank.Api.Services;

namespace WMBank.Api.Configuration;

public static class CloudServices
{
    public static void Register(IServiceCollection services, IConfiguration config)
    {
        switch (config["Storage:Provider"] ?? "Local")
        {
            case "Local":
                services.AddSingleton<IFileStorage, LocalFileStorage>();
                break;
            case "S3":
                if (string.IsNullOrWhiteSpace(config["Storage:Bucket"]))
                    throw new InvalidOperationException("Configure Storage:Bucket for S3.");
                services.AddSingleton<IAmazonS3>(_ => new AmazonS3Client(new AmazonS3Config
                {
                    RegionEndpoint = RegionEndpoint.GetBySystemName(config["Storage:Region"] ?? "ap-south-1"),
                    MaxErrorRetry = 1, Timeout = TimeSpan.FromSeconds(30)
                }));
                services.AddSingleton<IFileStorage, S3FileStorage>();
                break;
            default:
                throw new InvalidOperationException("Storage:Provider must be Local or S3.");
        }

        if (!config.GetValue<bool>("SNS:Enabled"))
        {
            services.AddSingleton<IDecisionEvents, DisabledDecisionEvents>();
            return;
        }
        var region = config["SNS:Region"] ?? "ap-south-1";
        if (config["SNS:TopicArn"]?.StartsWith($"arn:aws:sns:{region}:", StringComparison.Ordinal) != true)
            throw new InvalidOperationException("Configure a regional SNS topic ARN.");
        services.AddSingleton<IAmazonSimpleNotificationService>(_ => new AmazonSimpleNotificationServiceClient(
            new AmazonSimpleNotificationServiceConfig
            {
                RegionEndpoint = RegionEndpoint.GetBySystemName(region), MaxErrorRetry = 1,
                Timeout = TimeSpan.FromSeconds(3)
            }));
        services.AddSingleton<IDecisionEvents>(provider => new SnsDecisionEvents(
            () => provider.GetRequiredService<IAmazonSimpleNotificationService>(), config,
            provider.GetRequiredService<ILogger<SnsDecisionEvents>>()));
    }
}
