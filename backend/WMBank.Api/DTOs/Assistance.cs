namespace WMBank.Api.DTOs;

public record Sentiment(string Label, double? Positive, double? Negative, double? Neutral, double? Mixed);
public record SuggestedAction(string ActionCode, string Action, int Priority, string Reason);
public record Generation(string Summary, string SuggestedResponse, SuggestedAction[] NextBestActions,
    string[] PolicyReferences);
public record GeneratedText(Generation Content, int? InputTokens = null, int? OutputTokens = null,
    Sentiment? IncludedSentiment = null);
public record Policy(string Id, string Guidance);
public record SupportContext(string Category, string? Product, string? Status, string[] Proofs,
    Policy[] Policies, string Subject, ConversationText[] Conversation, string? LatestCustomerMessage = null);
public record ConversationText(string Author, string Text);
public record AnalysisResult(Guid Id, Sentiment? Sentiment, Generation? Generation, string SentimentProvider,
    string GenerativeProvider, string ModelIdentifier, string PromptVersion, DateTime GeneratedAtUtc,
    string Outcome, Guid TicketVersion, Guid? ApplicationVersion);
