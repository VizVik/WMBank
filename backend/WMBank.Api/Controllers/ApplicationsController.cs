using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WMBank.Api.Data;
using WMBank.Api.DTOs;
using WMBank.Api.Models;
using WMBank.Api.Services;

namespace WMBank.Api.Controllers;

[ApiController, Authorize(Roles = Roles.Customer), Route("api/applications")]
public sealed class ApplicationsController(ApplicationDbContext db, ApplicationWorkflow workflow,
    UserManager<ApplicationUser> users, DocumentService documents) : ControllerBase
{
    private string CustomerId => users.GetUserId(User)!;

    [HttpGet("/api/products")]
    public Task<ProductDto[]> Catalog() => db.Products.Where(p => p.IsActive).OrderBy(p => p.Id)
        .Select(p => new ProductDto(p.Id, p.Name, p.Description, p.ProductType, p.RequiredDocuments)).ToArrayAsync();

    [HttpGet]
    public Task<SummaryDto[]> List() => db.Applications.Where(a => a.CustomerId == CustomerId)
        .OrderByDescending(a => a.UpdatedAtUtc)
        .Select(a => new SummaryDto(a.Id, a.Reference, a.Product.Name, a.Status, a.UpdatedAtUtc)).ToArrayAsync();

    [HttpGet("{id:guid}")]
    public async Task<DetailDto> Detail(Guid id) =>
        ApplicationWorkflow.Detail(await workflow.CustomerApplication(id, CustomerId));

    [HttpPost]
    public async Task<IActionResult> Create(NewDraft request)
    {
        var id = await workflow.CreateAsync(request.ProductId, CustomerId);
        return CreatedAtAction(nameof(Detail), new { id }, new { id });
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Edit(Guid id, EditDraft request)
    {
        await workflow.EditAsync(await workflow.CustomerApplication(id, CustomerId), request);
        return NoContent();
    }

    [HttpPost("{id:guid}/submit")]
    public async Task<IActionResult> Submit(Guid id, VersionRequest request)
    {
        await workflow.SubmitAsync(await workflow.CustomerApplication(id, CustomerId), request.Version);
        return NoContent();
    }

    [HttpPost("{id:guid}/documents/{type}")]
    public async Task<IActionResult> Upload(Guid id, [FromRoute] DocumentType type,
        [FromForm] Guid version, IFormFile file)
    {
        await documents.UploadAsync(await workflow.CustomerApplication(id, CustomerId), type, version, file);
        return NoContent();
    }
}
