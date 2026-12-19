using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using WMBank.Api.Interfaces;
using WMBank.Api.Models;
using WMBank.Api.Services;

namespace WMBank.Api.Controllers;

[ApiController, Authorize(Roles = Roles.Customer + "," + Roles.BankingOfficer)]
[Route("api/applications/{id:guid}/documents")]
public sealed class DocumentsController(ApplicationWorkflow workflow, UserManager<ApplicationUser> users,
    IFileStorage storage) : ControllerBase
{
    [HttpGet("{documentId:guid}")]
    public async Task<IActionResult> Download(Guid id, Guid documentId)
    {
        var application = User.IsInRole(Roles.BankingOfficer)
            ? await workflow.OfficerApplication(id)
            : await workflow.CustomerApplication(id, users.GetUserId(User)!);
        var document = application.Documents.SingleOrDefault(d => d.Id == documentId);
        if (document is null) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, no-store";
        try
        {
            return File(await storage.ReadAsync(document.StorageKey), document.ContentType, document.FileName);
        }
        catch (FileNotFoundException) { return NotFound(); }
    }
}
