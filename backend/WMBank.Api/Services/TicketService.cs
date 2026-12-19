using Microsoft.EntityFrameworkCore;
using WMBank.Api.Data;
using WMBank.Api.DTOs;
using WMBank.Api.Models;
using static WMBank.Api.Models.TicketStatus;

namespace WMBank.Api.Services;

public sealed class TicketService(ApplicationDbContext db)
{
    public IQueryable<SupportTicket> Owned(string customer) => db.Tickets.Where(t => t.CustomerId == customer);
    public IQueryable<SupportTicket> Queue(string agent) =>
        db.Tickets.Where(t => t.AssignedAgentId == null || t.AssignedAgentId == agent);

    public static Task<TicketRow[]> ListAsync(IQueryable<SupportTicket> query) =>
        query.OrderByDescending(t => t.UpdatedAtUtc).Select(t => new TicketRow(t.Id, t.Reference, t.Subject,
            t.Category, t.Status, t.Priority, t.UpdatedAtUtc, t.AssignedAgentId != null)).ToArrayAsync();

    public static async Task<SupportTicket> LoadAsync(IQueryable<SupportTicket> query, Guid id) =>
        await query.Include(t => t.Messages).SingleOrDefaultAsync(t => t.Id == id)
        ?? throw new WorkflowError("Ticket not found.", 404);

    public async Task<SupportTicket> AssignedAsync(Guid id, string agent, Guid version)
    {
        var ticket = await LoadAsync(Queue(agent), id);
        if (ticket.AssignedAgentId != agent) throw new WorkflowError("Claim this ticket first.", 403);
        if (ticket.Status == Resolved) throw new WorkflowError("Ticket is resolved.", 409);
        CheckVersion(ticket, version);
        return ticket;
    }

    public async Task<Guid> CreateAsync(string customer, CreateTicket input)
    {
        if (!Enum.IsDefined(input.Category) || input.Subject.Trim().Length < 3)
            throw new WorkflowError("Select a category and enter a subject of at least three characters.");
        if (input.ApplicationId.HasValue && !await db.Applications.AnyAsync(a =>
            a.Id == input.ApplicationId && a.CustomerId == customer))
            throw new WorkflowError("Application not found.", 404);
        var ticket = new SupportTicket
        {
            CustomerId = customer, Subject = input.Subject.Trim(), Category = input.Category,
            ApplicationId = input.ApplicationId
        };
        ticket.Messages.Add(new TicketMessage { SenderUserId = customer, Body = input.Body.Trim() });
        db.Tickets.Add(ticket);
        await db.SaveChangesAsync();
        return ticket.Id;
    }

    public async Task<CaseContext?> ContextAsync(SupportTicket ticket)
    {
        if (ticket.ApplicationId == null) return null;
        // Recheck ownership and project only customer-facing status information.
        return await db.Applications.Where(a => a.Id == ticket.ApplicationId && a.CustomerId == ticket.CustomerId)
            .Select(a => new CaseContext(a.Version, a.Product.Name, a.Status,
                a.Documents.Select(d => new ProofState(d.DocumentType, d.VerificationStatus)).ToArray()))
            .SingleOrDefaultAsync();
    }

    public async Task<TicketDetail> DetailAsync(SupportTicket t)
    {
        var row = new TicketRow(t.Id, t.Reference, t.Subject, t.Category, t.Status, t.Priority,
            t.UpdatedAtUtc, t.AssignedAgentId != null);
        var messages = t.Messages.OrderBy(m => m.Id).Select(m => new ConversationLine(
            m.SenderUserId == t.CustomerId ? "Customer" : "Agent", m.Body, m.CreatedAtUtc, m.AiAssisted)).ToArray();
        return new TicketDetail(row, t.Version, await ContextAsync(t), messages);
    }

    public Task ClaimAsync(SupportTicket ticket, string agent, Guid version)
    {
        if (ticket.AssignedAgentId != null || ticket.Status != Open)
            throw new WorkflowError("Ticket already claimed.", 409);
        ticket.AssignedAgentId = agent;
        ticket.Status = InProgress;
        return SaveAsync(ticket, version);
    }

    public async Task ReplyAsync(SupportTicket ticket, string sender, Reply input)
    {
        if (ticket.Status == Resolved) throw new WorkflowError("Reopen the ticket first.", 409);
        var customer = sender == ticket.CustomerId;
        if (input.AnalysisId.HasValue)
        {
            var context = await ContextAsync(ticket);
            var current = context?.Version;
            if (customer || !await db.Analyses.AnyAsync(r => r.Id == input.AnalysisId && r.AgentId == sender &&
                r.TicketId == ticket.Id && r.TicketVersion == ticket.Version && r.ApplicationVersion == current &&
                (r.Outcome == "Complete" || r.Outcome == "GenerationOnly")))
                throw new WorkflowError("Suggestion is stale. Refresh and review the conversation.", 409);
        }
        ticket.Messages.Add(new TicketMessage
        {
            SenderUserId = sender, Body = input.Body.Trim(), AiAssisted = input.AnalysisId.HasValue
        });
        if (!customer) ticket.Status = AwaitingCustomer;
        else if (ticket.AssignedAgentId != null) ticket.Status = InProgress;
        await SaveAsync(ticket, input.Version);
    }

    public Task ReopenAsync(SupportTicket ticket, Guid version)
    {
        if (ticket.Status != Resolved) throw new WorkflowError("Only resolved tickets can reopen.", 409);
        ticket.ResolvedAtUtc = null;
        ticket.AssignedAgentId = null;
        ticket.Status = Open;
        return SaveAsync(ticket, version);
    }

    public Task ChangeStatusAsync(SupportTicket ticket, SetStatus input)
    {
        if (ticket.Status == input.Status || input.Status is not (InProgress or AwaitingCustomer or Resolved))
            throw new WorkflowError("Invalid status change.", 409);
        ticket.Status = input.Status;
        if (input.Status == Resolved) ticket.ResolvedAtUtc = DateTime.UtcNow;
        return SaveAsync(ticket, input.Version);
    }

    public Task ChangePriorityAsync(SupportTicket ticket, SetPriority input)
    {
        if (!Enum.IsDefined(input.Priority)) throw new WorkflowError("Invalid priority.");
        ticket.Priority = input.Priority;
        return SaveAsync(ticket, input.Version);
    }

    private static void CheckVersion(SupportTicket ticket, Guid version)
    {
        if (ticket.Version != version) throw new WorkflowError("Ticket changed. Refresh before continuing.", 409);
    }

    private async Task SaveAsync(SupportTicket ticket, Guid version)
    {
        CheckVersion(ticket, version);
        ticket.UpdatedAtUtc = DateTime.UtcNow;
        ticket.Version = Guid.NewGuid();
        await db.SaveChangesAsync();
    }
}
