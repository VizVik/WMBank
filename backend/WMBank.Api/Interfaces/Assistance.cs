using WMBank.Api.DTOs;

namespace WMBank.Api.Interfaces;

public interface ISentimentAnalyzer
{
    string Provider { get; }
    Task<Sentiment> AnalyzeAsync(string text, CancellationToken cancellation);
}

public interface IGenerativeAssistant
{
    string Provider { get; }
    string Model { get; }
    Task<GeneratedText> GenerateAsync(SupportContext context, string? sentiment, CancellationToken cancellation);
}
