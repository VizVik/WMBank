using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace WMBank.Api.Models;

public enum TicketCategory { ApplicationStatus, KycDocuments, ProfileAndAccount, ProductInformation, TechnicalIssue, Other }
public enum TicketStatus { Open, InProgress, AwaitingCustomer, Resolved }
public enum TicketPriority { Low, Normal, High, Urgent }

[Index(nameof(Reference), IsUnique = true)]
[Index(nameof(CustomerId), nameof(UpdatedAtUtc))]
[Index(nameof(AssignedAgentId), nameof(Status))]
public sealed class SupportTicket
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Reference { get; set; } = "WM-T-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
    public required string CustomerId { get; set; }
    public Guid? ApplicationId { get; set; }
    [MaxLength(140)] public required string Subject { get; set; }
    public TicketCategory Category { get; set; }
    public TicketStatus Status { get; set; }
    public TicketPriority Priority { get; set; } = TicketPriority.Normal;
    public string? AssignedAgentId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ResolvedAtUtc { get; set; }
    [ConcurrencyCheck] public Guid Version { get; set; } = Guid.NewGuid();
    public List<TicketMessage> Messages { get; } = [];
}

[Index(nameof(TicketId), nameof(CreatedAtUtc))]
public sealed class TicketMessage
{
    public long Id { get; set; }
    public Guid TicketId { get; set; }
    public required string SenderUserId { get; set; }
    [MaxLength(2000)] public required string Body { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool AiAssisted { get; set; }
}

public sealed class AiAnalysisRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TicketId { get; set; }
    public Guid TicketVersion { get; set; }
    public Guid? ApplicationVersion { get; set; }
    public required string AgentId { get; set; }
    public required string SentimentProvider { get; set; }
    public required string GenerativeProvider { get; set; }
    public required string ModelIdentifier { get; set; }
    public required string PromptVersion { get; set; }
    public required string Outcome { get; set; }
    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public long LatencyMs { get; set; }
    public int? InputTokens { get; set; }
    public int? OutputTokens { get; set; }
}
