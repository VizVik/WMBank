using System.ComponentModel.DataAnnotations;
using WMBank.Api.Models;

namespace WMBank.Api.DTOs;

public record CreateTicket([Required, StringLength(140, MinimumLength = 3)] string Subject,
    TicketCategory Category, [Required, MaxLength(2000)] string Body, Guid? ApplicationId);
public record Reply(Guid Version, [Required, MaxLength(2000)] string Body, Guid? AnalysisId = null);
public record SetStatus(Guid Version, TicketStatus Status);
public record SetPriority(Guid Version, TicketPriority Priority);
public record TicketRow(Guid Id, string Reference, string Subject, TicketCategory Category, TicketStatus Status,
    TicketPriority Priority, DateTime UpdatedAtUtc, bool Assigned);
public record ConversationLine(string Sender, string Body, DateTime CreatedAtUtc, bool AiAssisted);
public record ProofState(DocumentType Type, VerificationStatus Status);
public record CaseContext(Guid Version, string Product, ApplicationStatus Status, ProofState[] Proofs);
public record TicketDetail(TicketRow Ticket, Guid Version, CaseContext? Application, ConversationLine[] Messages);
