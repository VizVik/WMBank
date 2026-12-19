using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using WMBank.Api.DTOs;
using WMBank.Api.Models;
using WMBank.Api.Services;

namespace WMBank.Api.Controllers;

[ApiController, Authorize(Roles = Roles.SupportAgent), Route("api/support/tickets")]
public sealed class SupportController(TicketService tickets, UserManager<ApplicationUser> users) : ControllerBase
{
    private string Agent => users.GetUserId(User)!;
    private Task<SupportTicket> Visible(Guid id) => TicketService.LoadAsync(tickets.Queue(Agent), id);

    [HttpGet]
    public Task<TicketRow[]> Queue(string? search, TicketStatus? status, TicketPriority? priority, TicketCategory? category)
    {
        var query = tickets.Queue(Agent);
        if (status.HasValue) query = query.Where(t => t.Status == status);
        if (priority.HasValue) query = query.Where(t => t.Priority == priority);
        if (category.HasValue) query = query.Where(t => t.Category == category);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(t => t.Reference.ToLower().Contains(term) || t.Subject.ToLower().Contains(term));
        }
        return TicketService.ListAsync(query);
    }

    [HttpGet("{id:guid}")]
    public async Task<TicketDetail> Detail(Guid id) => await tickets.DetailAsync(await Visible(id));

    [HttpPost("{id:guid}/assign")]
    public async Task<IActionResult> Claim(Guid id, VersionRequest input)
    {
        await tickets.ClaimAsync(await Visible(id), Agent, input.Version);
        return NoContent();
    }

    [HttpPost("{id:guid}/messages")]
    public async Task<IActionResult> Message(Guid id, Reply input)
    {
        await tickets.ReplyAsync(await tickets.AssignedAsync(id, Agent, input.Version), Agent, input);
        return NoContent();
    }

    [HttpPost("{id:guid}/status")]
    public async Task<IActionResult> Status(Guid id, SetStatus input)
    {
        await tickets.ChangeStatusAsync(await tickets.AssignedAsync(id, Agent, input.Version), input);
        return NoContent();
    }

    [HttpPost("{id:guid}/priority")]
    public async Task<IActionResult> Priority(Guid id, SetPriority input)
    {
        await tickets.ChangePriorityAsync(await tickets.AssignedAsync(id, Agent, input.Version), input);
        return NoContent();
    }

    [HttpPost("{id:guid}/analyze"), EnableRateLimiting("analysis")]
    public Task<AnalysisResult> Analyze(Guid id, VersionRequest input, [FromServices] AssistanceService ai,
        CancellationToken cancellation) => ai.AnalyzeAsync(id, Agent, input.Version, cancellation);
}
