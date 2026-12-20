using System.Diagnostics;
using WMBank.Api.Configuration;
using WMBank.Api.Data;
using WMBank.Api.DTOs;
using WMBank.Api.Interfaces;
using WMBank.Api.Models;

namespace WMBank.Api.Services;

public sealed class AssistanceService(ApplicationDbContext db, TicketService tickets, AiSettings settings,
    IGenerativeAssistant generator, ISentimentAnalyzer? sentiment = null)
{
    public static void Validate(Generation result, Policy[] policies)
    {
        static bool Invalid(string? value, int max) => string.IsNullOrWhiteSpace(value) || value.Length > max;
        if (Invalid(result.Summary, 1000) || Invalid(result.SuggestedResponse, 1800) ||
            result.NextBestActions is not { Length: >= 1 and <= 5 } ||
            result.PolicyReferences is not { Length: >= 1 and <= 5 } ||
            result.PolicyReferences.Distinct().Count() != result.PolicyReferences.Length ||
            result.PolicyReferences.Any(id => !policies.Any(p => p.Id == id)))
            throw new InvalidDataException();

        var priority = 1;
        foreach (var action in result.NextBestActions)
        {
            if (action == null || action.Priority != priority++ || Invalid(action.Action, 300) ||
                Invalid(action.Reason, 400) || action.ActionCode is not ("CHECK" or "CLARIFY" or "UPDATE" or "ESCALATE"))
                throw new InvalidDataException();
        }
    }

    private async Task<T?> Attempt<T>(Func<CancellationToken, Task<T>> request, CancellationToken cancellation)
        where T : class
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(settings.TimeoutSeconds, 1, 120)));
        try { return await request(timeout.Token).WaitAsync(timeout.Token); }
        catch (Exception) when (!cancellation.IsCancellationRequested)
        {
            // Keep provider payloads and credential errors out of responses and logs.
            return null;
        }
    }

    public async Task<AnalysisResult> AnalyzeAsync(Guid id, string agent, Guid version, CancellationToken cancellation)
    {
        var ticket = await tickets.AssignedAsync(id, agent, version);
        var application = await tickets.ContextAsync(ticket);
        var context = SupportContextBuilder.Build(ticket, application, settings.ContextChars);
        var timer = Stopwatch.StartNew();
        var latest = ticket.Messages.Where(m => m.SenderUserId == ticket.CustomerId).MaxBy(m => m.Id)!;
        var text = SupportContextBuilder.Redact(latest.Body);
        text = text[..Math.Min(1500, text.Length)];
        // Combined providers classify the latest customer turn in the generation request.
        var sentimentProvider = sentiment?.Provider ?? generator.Provider;
        Sentiment? tone = null;
        if (sentiment is null)
            context = context with { LatestCustomerMessage = text };
        else
            tone = await Attempt(async token =>
            {
                if (text == "[sensitive message withheld]") throw new InvalidDataException();
                var value = await sentiment.AnalyzeAsync(text, token);
                double?[] scores = [value.Positive, value.Negative, value.Neutral, value.Mixed];
                if (value.Label is not ("Positive" or "Negative" or "Neutral" or "Mixed") ||
                    scores.Any(s => s.HasValue && (!double.IsFinite(s.Value) || s < 0 || s > 1)) ||
                    (scores.Any(s => s.HasValue) && scores.Any(s => !s.HasValue)))
                    throw new InvalidDataException();
                return value;
            }, cancellation);
        var generated = await Attempt(async token =>
        {
            var value = await generator.GenerateAsync(context, tone?.Label, token);
            Validate(value.Content, context.Policies);
            return value;
        }, cancellation);
        tone ??= generated?.IncludedSentiment;
        var outcome = (tone, generated) switch
        {
            (null, null) => "Unavailable", (null, _) => "GenerationOnly",
            (_, null) => "SentimentOnly", _ => "Complete"
        };
        var record = new AiAnalysisRecord
        {
            TicketId = id, TicketVersion = version, ApplicationVersion = application?.Version, AgentId = agent,
            SentimentProvider = sentimentProvider, GenerativeProvider = generator.Provider,
            ModelIdentifier = generator.Model, PromptVersion = sentiment is null ? "wm-combined-v2" : "wm-support-v2", Outcome = outcome,
            LatencyMs = timer.ElapsedMilliseconds, InputTokens = generated?.InputTokens, OutputTokens = generated?.OutputTokens
        };
        db.Analyses.Add(record);
        await db.SaveChangesAsync(cancellation);
        return new AnalysisResult(record.Id, tone, generated?.Content, sentimentProvider, generator.Provider,
            generator.Model, record.PromptVersion, record.GeneratedAtUtc, outcome, version, application?.Version);
    }
}
