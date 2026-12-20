using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using WMBank.Api.Configuration;
using WMBank.Api.DTOs;
using WMBank.Api.Interfaces;

namespace WMBank.Api.Services;

public sealed class GroqAssistant(HttpClient client, AiSettings settings, string? apiKey,
    ILogger<GroqAssistant>? diagnostics = null) : IGenerativeAssistant
{
    public string Provider => "Groq";
    public string Model => settings.ModelId;

    private sealed record Answer(string Sentiment, Generation Generation);

    private static readonly JsonSerializerOptions OutputOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        AllowDuplicateProperties = false,
        MaxDepth = 8
    };

    private static readonly JsonElement Schema = JsonSerializer.Deserialize<JsonElement>($$"""
        {
          "type":"object","additionalProperties":false,
          "required":["sentiment","generation"],
          "properties":{
            "sentiment":{"type":"string","enum":["Positive","Negative","Neutral","Mixed"]},
            "generation":{{SupportPrompt.Schema}}
          }
        }
        """);

    public async Task<GeneratedText> GenerateAsync(SupportContext context, string? sentiment, CancellationToken cancellation)
    {
        if (string.IsNullOrWhiteSpace(apiKey) || apiKey.Any(char.IsWhiteSpace))
        {
            diagnostics?.LogWarning("Groq failure: MissingOrInvalidKey");
            throw new InvalidOperationException("Assistance unavailable.");
        }
        if (string.IsNullOrWhiteSpace(context.LatestCustomerMessage)
            || context.LatestCustomerMessage == "[sensitive message withheld]")
        {
            diagnostics?.LogWarning("Groq failure: WithheldMessage");
            throw new InvalidOperationException("Assistance unavailable.");
        }

        var trusted = JsonSerializer.Serialize(new { context.Product, context.Status, context.Proofs, context.Policies });
        var userData = JsonSerializer.Serialize(new
        {
            context.Subject, context.Category, context.Conversation, context.LatestCustomerMessage
        });
        var instructions = SupportPrompt.Instructions +
            " Classify sentiment only from LatestCustomerMessage. Include 1 to 5 policy IDs. Verified context: " + trusted;
        var payload = new
        {
            model = Model,
            messages = new[]
            {
                new { role = "system", content = instructions },
                new { role = "user", content = userData }
            },
            max_completion_tokens = Math.Clamp(settings.MaxTokens, 256, 4096),
            response_format = new
            {
                type = "json_schema",
                json_schema = new { name = "wm_support", strict = true, schema = Schema }
            }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.groq.com/openai/v1/chat/completions");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        var body = JsonSerializer.SerializeToNode(payload)!.AsObject();
        if (Model is "openai/gpt-oss-20b" or "openai/gpt-oss-120b")
            body["reasoning_effort"] = "low";
        request.Content = JsonContent.Create(body);

        int? status = null, completionTokens = null, reasoningTokens = null;
        string? requestId = null, code = null, finish = null;
        var category = "Transport";
        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation);
            status = (int)response.StatusCode;
            if (response.Headers.TryGetValues("x-request-id", out var ids))
                requestId = SafeRequestId(ids.FirstOrDefault());
            category = status switch
            {
                401 or 403 => "AccessDenied",
                429 => "RateLimit",
                >= 500 => "ProviderFailure",
                _ => response.IsSuccessStatusCode ? "InvalidEnvelope" : "RequestRejected"
            };
            await response.Content.LoadIntoBufferAsync(128 * 1024, cancellation);
            using var document = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(cancellation));
            var root = document.RootElement;
            if (root.TryGetProperty("x_groq", out var metadata))
                requestId ??= SafeRequestId(ReadString(metadata, "id"));
            if (!response.IsSuccessStatusCode)
            {
                if (root.TryGetProperty("error", out var error))
                    code = SafeCode(ReadString(error, "code") ?? ReadString(error, "type"));
                response.EnsureSuccessStatusCode();
            }

            // Optional usage metadata must never invalidate an otherwise valid draft.
            int? input = null;
            if (root.TryGetProperty("usage", out var usage) && usage.ValueKind == JsonValueKind.Object)
            {
                input = Count(usage, "prompt_tokens");
                completionTokens = Count(usage, "completion_tokens");
                if (usage.TryGetProperty("completion_tokens_details", out var details))
                    reasoningTokens = Count(details, "reasoning_tokens");
            }
            var choice = root.GetProperty("choices").EnumerateArray().Single();
            finish = ReadString(choice, "finish_reason") switch
            {
                "stop" => "stop", "length" => "length", "content_filter" => "content_filter",
                "tool_calls" => "tool_calls", _ => "other"
            };
            if (finish != "stop")
            {
                category = finish == "length" ? "Truncated" : "Incomplete";
                throw new InvalidDataException();
            }
            category = "InvalidContent";
            var raw = choice.GetProperty("message").GetProperty("content").GetString();
            if (raw is null || raw.Length > 12000) throw new InvalidDataException();

            category = "InvalidJsonOrSchema";
            var answer = JsonSerializer.Deserialize<Answer>(raw, OutputOptions) ?? throw new InvalidDataException();
            category = "InvalidSentiment";
            if (answer.Sentiment is not ("Positive" or "Negative" or "Neutral" or "Mixed"))
                throw new InvalidDataException();
            category = "InvalidGeneration";
            AssistanceService.Validate(answer.Generation, context.Policies);
            var tone = new Sentiment(answer.Sentiment, null, null, null, null);
            return new GeneratedText(answer.Generation, input, completionTokens, tone);
        }
        catch (Exception failure)
        {
            // Never log exception messages, provider bodies, ticket text or authorization headers.
            if (failure is OperationCanceledException) category = "TimeoutOrCancellation";
            diagnostics?.LogWarning(
                "Groq failure: {Category} HTTP {Status} code {Code} request {RequestId} finish {Finish} completion {CompletionTokens} reasoning {ReasoningTokens}",
                category, status, code, requestId, finish, completionTokens, reasoningTokens);
            throw;
        }
    }

    private static string? ReadString(JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static int? Count(JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var count) && count >= 0 ? count : null;

    private static string? SafeRequestId(string? id) =>
        id is { Length: <= 80 } && (Guid.TryParseExact(id, "D", out _) ||
            System.Text.RegularExpressions.Regex.IsMatch(id, @"\Areq_[a-zA-Z0-9]{8,64}\z")) ? id : null;

    private static string? SafeCode(string? code) => code switch
    {
        "invalid_api_key" or "invalid_request_error" or "model_not_found" or "model_decommissioned"
            or "rate_limit_exceeded" or "json_validate_failed" or "context_length_exceeded"
            or "invalid_value" or "server_error" or "insufficient_quota" or "permission_denied"
            or "invalid_json_schema" or "invalid_parameters" => code,
        null => null,
        _ => "other"
    };
}
