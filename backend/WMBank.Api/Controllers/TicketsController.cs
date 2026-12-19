using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using WMBank.Api.DTOs;
using WMBank.Api.Models;
using WMBank.Api.Services;

namespace WMBank.Api.Controllers;

[ApiController, Authorize(Roles = Roles.Customer), Route("api/tickets")]
public sealed class TicketsController(TicketService tickets, UserManager<ApplicationUser> users) : ControllerBase
{
    private string Customer => users.GetUserId(User)!;
    private Task<SupportTicket> Own(Guid id) => TicketService.LoadAsync(tickets.Owned(Customer), id);

    [HttpGet]
    public Task<TicketRow[]> List() => TicketService.ListAsync(tickets.Owned(Customer));

    [HttpGet("{id:guid}")]
    public async Task<TicketDetail> Detail(Guid id) => await tickets.DetailAsync(await Own(id));

    [HttpPost]
    public async Task<IActionResult> Create(CreateTicket input)
    {
        var id = await tickets.CreateAsync(Customer, input);
        return CreatedAtAction(nameof(Detail), new { id }, new { id });
    }

    [HttpPost("{id:guid}/messages")]
    public async Task<IActionResult> Message(Guid id, Reply input)
    {
        await tickets.ReplyAsync(await Own(id), Customer, input);
        return NoContent();
    }

    [HttpPost("{id:guid}/reopen")]
    public async Task<IActionResult> Reopen(Guid id, VersionRequest input)
    {
        await tickets.ReopenAsync(await Own(id), input.Version);
        return NoContent();
    }
}
