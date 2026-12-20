using Amazon;
using Amazon.BedrockRuntime;
using Amazon.Comprehend;
using WMBank.Api.Interfaces;
using WMBank.Api.Services;

namespace WMBank.Api.Configuration;

public sealed class AiSettings
{
    public string Provider { get; set; } = "Mock";
    public string Region { get; set; } = "";
    public string ModelId { get; set; } = "";
    public string SentimentProvider { get; set; } = "Comprehend";
    public string? SentimentModelId { get; set; }
    public bool NativeSchema { get; set; } = true;
    public int ContextChars { get; set; } = 4000;
    public int MaxTokens { get; set; } = 900;
    public int TimeoutSeconds { get; set; } = 25;

    public static void Register(IServiceCollection services, IConfiguration config)
    {
        var settings = config.GetSection("AI").Get<AiSettings>() ?? new AiSettings();
        services.AddSingleton(settings);
        services.AddScoped<AssistanceService>();
        if (settings.Provider == "Mock")
        {
            services.AddSingleton<ISentimentAnalyzer, MockSentimentAnalyzer>();
            services.AddSingleton<IGenerativeAssistant, MockAiAssistant>();
            return;
        }
        if (settings.Provider == "Groq")
        {
            if (string.IsNullOrWhiteSpace(settings.ModelId))
                settings.ModelId = "openai/gpt-oss-20b";

            if (config["AI:MaxTokens"] is null)
                settings.MaxTokens = 2048;

            services.AddHttpClient("Groq")
                .RemoveAllLoggers()
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
                .AddTypedClient<IGenerativeAssistant>((client, provider) =>
                {
                    var development = provider.GetRequiredService<IHostEnvironment>().IsDevelopment();
                    var logger = development ? provider.GetRequiredService<ILogger<GroqAssistant>>() : null;
                    return new GroqAssistant(client, settings, config["GROQ_API_KEY"], logger);
                });
            return;
        }
        // Resolve clients only during an explicit request so missing credentials cannot break manual support.
        RegionEndpoint Region()
        {
            if (settings.Provider != "AWS" || string.IsNullOrWhiteSpace(settings.Region))
                throw new InvalidOperationException("AI provider or region missing.");
            return RegionEndpoint.GetBySystemName(settings.Region);
        }
        services.AddSingleton<IAmazonComprehend>(_ => new AmazonComprehendClient(
            new AmazonComprehendConfig { RegionEndpoint = Region(), MaxErrorRetry = 1 }));
        services.AddSingleton<IAmazonBedrockRuntime>(_ => new AmazonBedrockRuntimeClient(
            new AmazonBedrockRuntimeConfig { RegionEndpoint = Region(), MaxErrorRetry = 1 }));
        services.AddSingleton<ISentimentAnalyzer>(provider => settings.SentimentProvider switch
        {
            "Bedrock" => new BedrockSentimentAnalyzer(() => provider.GetRequiredService<IAmazonBedrockRuntime>(), settings),
            "Comprehend" => new ComprehendSentimentAnalyzer(() => provider.GetRequiredService<IAmazonComprehend>()),
            _ => throw new InvalidOperationException("Select Bedrock or Comprehend for sentiment.")
        });
        services.AddSingleton<IGenerativeAssistant>(provider =>
            new BedrockAiAssistant(() => provider.GetRequiredService<IAmazonBedrockRuntime>(), settings));
    }
}
