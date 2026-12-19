using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WMBank.Api.Data;
using WMBank.Api.DTOs;
using WMBank.Api.Models;
using WMBank.Api.Services;

namespace WMBank.Api.Controllers;

[ApiController, Authorize(Roles = Roles.BankingOfficer), Route("api/officer/applications")]
public sealed class OfficerController(ApplicationDbContext db, ApplicationWorkflow workflow,
    UserManager<ApplicationUser> users, DocumentService documents) : ControllerBase
{
    private string OfficerId => users.GetUserId(User)!;

    [HttpGet]
    public Task<SummaryDto[]> Queue(ApplicationStatus? status, string? search)
    {
        var query = db.Applications.Where(a => a.Status != ApplicationStatus.Draft);
        if (status.HasValue) query = query.Where(a => a.Status == status.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToUpperInvariant();
            query = query.Where(a => a.Reference.Contains(term));
        }
        return query.OrderByDescending(a => a.UpdatedAtUtc)
            .Select(a => new SummaryDto(a.Id, a.Reference, a.Product.Name, a.Status, a.UpdatedAtUtc)).ToArrayAsync();
    }

    [HttpGet("{id:guid}")]
    public async Task<DetailDto> Detail(Guid id) => ApplicationWorkflow.Detail(await workflow.OfficerApplication(id));

    [HttpPost("{id:guid}/review")]
    public async Task<IActionResult> Review(Guid id, VersionRequest request)
    {
        await workflow.ReviewAsync(await workflow.OfficerApplication(id), request.Version, OfficerId);
        return NoContent();
    }

    [HttpPost("{id:guid}/approve")]
    public Task<IActionResult> Approve(Guid id, DecisionRequest request) => Decide(id, request, ApplicationStatus.Approved);

    [HttpPost("{id:guid}/reject")]
    public Task<IActionResult> Reject(Guid id, DecisionRequest request) => Decide(id, request, ApplicationStatus.Rejected);

    [HttpPost("{id:guid}/correction")]
    public Task<IActionResult> Correction(Guid id, DecisionRequest request) => Decide(id, request, ApplicationStatus.NeedsCorrection);

    private async Task<IActionResult> Decide(Guid id, DecisionRequest request, ApplicationStatus status)
    {
        await workflow.DecideAsync(await workflow.OfficerApplication(id), request, status, OfficerId);
        return NoContent();
    }

    [HttpPost("{id:guid}/documents/{documentId:guid}/verify")]
    public Task<IActionResult> Verify(Guid id, Guid documentId, DecisionRequest request) =>
        CheckDocument(id, documentId, request, true);

    [HttpPost("{id:guid}/documents/{documentId:guid}/reject")]
    public Task<IActionResult> RejectDocument(Guid id, Guid documentId, DecisionRequest request) =>
        CheckDocument(id, documentId, request, false);

    private async Task<IActionResult> CheckDocument(Guid id, Guid documentId, DecisionRequest request, bool accepted)
    {
        await documents.VerifyAsync(await workflow.OfficerApplication(id), documentId, request, OfficerId, accepted);
        return NoContent();
    }
}
