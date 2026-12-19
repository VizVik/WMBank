using WMBank.Api.DTOs;
using WMBank.Api.Interfaces;

namespace WMBank.Api.Services;

public sealed class MockSentimentAnalyzer : ISentimentAnalyzer
{
    public string Provider => "Mock sentiment";
    public Task<Sentiment> AnalyzeAsync(string text, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        var lower = text.ToLowerInvariant();
        var positive = new[] { "happy", "thanks", "great", "love" }.Any(lower.Contains);
        var negative = new[] { "delay", "angry", "frustrated", "failed", "upset", "unreadable" }.Any(lower.Contains);
        var label = (positive, negative) switch
        {
            (true, true) => "Mixed",
            (true, false) => "Positive",
            (false, true) => "Negative",
            _ => "Neutral"
        };
        return Task.FromResult(new Sentiment(label, null, null, null, null));
    }
}

public sealed class MockAiAssistant : IGenerativeAssistant
{
    public string Provider => "Mock assistant";
    public string Model => "Local rules v1";

    public Task<GeneratedText> GenerateAsync(SupportContext context, string? sentiment, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        var topic = context.Category switch
        {
            "ApplicationStatus" => "application progress",
            "KycDocuments" => "document verification",
            "ProfileAndAccount" => "profile or account access",
            "ProductInformation" => "product information",
            "TechnicalIssue" => "a technical issue",
            _ => "a support request"
        };
        var status = context.Status == null ? "No application linked." : $"{context.Product} status: {context.Status}.";
        var guidance = context.Policies[0].Id switch
        {
            "WM-FINAL" => $"Your application shows {context.Status}. You can review the decision in your application timeline. I can help clarify any questions.",
            "WM-FIX" => "Please follow the correction instructions in your application history and resubmit.",
            "WM-PROOF" => "Please check the rejected proof in your application. I can help clarify the next steps.",
            "WM-KYC" => "I can check the verification status with our review team. Please keep documents out of this conversation.",
            "WM-PRODUCT" => "Our Products page lists savings accounts, credit cards and personal loans. Which option interests you?",
            "WM-ACCESS" => "Please check your sign-in email and describe the issue without sharing passwords or codes.",
            "WM-REVIEW" when context.Status != null => $"Your application currently shows {context.Status}. I can check with the review team.",
            _ => "Could you clarify the issue without including sensitive information?"
        };
        var opening = sentiment is "Negative" or "Mixed" ? "I'm sorry this has been frustrating." : "Thank you for contacting WMBank.";
        var actions = context.Policies.Select((p, i) => new SuggestedAction(
            p.Id == "WM-ESC" ? "ESCALATE" : "CHECK", p.Guidance, i + 1, $"Relevant to {topic}.")).ToArray();
        var content = new Generation($"Customer needs help with {topic}. {status}", $"{opening} {guidance}",
            actions, context.Policies.Select(p => p.Id).ToArray());
        return Task.FromResult(new GeneratedText(content));
    }
}
