using Microsoft.EntityFrameworkCore;
using WMBank.Api.Data;
using WMBank.Api.DTOs;
using WMBank.Api.Models;
using static WMBank.Api.Models.ApplicationStatus;

namespace WMBank.Api.Services;

public sealed class ApplicationWorkflow(ApplicationDbContext db, IDecisionEvents events)
{
    public Task<BankingApplication> CustomerApplication(Guid id, string customerId) =>
        Load(db.Applications.Where(a => a.CustomerId == customerId), id);

    // Shared officer queue. No officer has access to unsubmitted drafts.
    public Task<BankingApplication> OfficerApplication(Guid id) =>
        Load(db.Applications.Where(a => a.Status != Draft), id);

    private static async Task<BankingApplication> Load(IQueryable<BankingApplication> query, Guid id)
    {
        return await query.Include(a => a.Product).Include(a => a.Customer).ThenInclude(c => c.User)
            .Include(a => a.Documents).Include(a => a.History).AsSingleQuery()
            .SingleOrDefaultAsync(a => a.Id == id) ?? throw new WorkflowError("Application not found.", 404);
    }

    public static DetailDto Detail(BankingApplication application)
    {
        var product = application.Product;
        var customer = application.Customer;
        var productInfo = new ProductDto(product.Id, product.Name, product.Description,
            product.ProductType, product.RequiredDocuments);
        var fields = new ApplicationFields(application.Purpose, application.Occupation,
            application.EmploymentType, application.Amount, application.TenureMonths);
        var profile = new ProfileResponse(customer.User.Email!, customer.FullName,
            customer.PhoneNumber, customer.Address, customer.City, customer.PostalCode);
        var documents = application.Documents.Select(d => new DocumentDto(d.Id, d.DocumentType,
            d.FileName, d.Size, d.VerificationStatus, d.UploadedAtUtc, d.Remarks)).ToArray();
        var history = application.History.OrderBy(h => h.ChangedAtUtc)
            .Select(h => new HistoryDto(h.PreviousStatus, h.NewStatus, h.ChangedAtUtc, h.Reason))
            .ToArray();

        return new DetailDto(application.Id, application.Reference, productInfo, application.Status,
            application.Version, fields, profile, application.CreatedAtUtc, application.SubmittedAtUtc,
            application.DecisionReason, documents, history);
    }

    public async Task<Guid> CreateAsync(int productId, string customerId)
    {
        if (!await db.Products.AnyAsync(p => p.Id == productId && p.IsActive))
            throw new WorkflowError("Product unavailable.", 404);
        var application = new BankingApplication { ProductId = productId, CustomerId = customerId };
        application.History.Add(new ApplicationStatusHistory
        {
            ChangedByUserId = customerId, NewStatus = Draft, ChangedAtUtc = application.CreatedAtUtc,
            Reason = "Draft created"
        });
        db.Applications.Add(application);
        await db.SaveChangesAsync();
        return application.Id;
    }

    public static void RequireEditable(BankingApplication application)
    {
        if (application.Status is not (Draft or NeedsCorrection))
            throw new WorkflowError("Only drafts and returned applications can be edited.", 409);
    }

    public async Task EditAsync(BankingApplication a, EditDraft request)
    {
        RequireEditable(a);
        var fields = request.Fields;
        if (fields.Amount is decimal amount && decimal.Round(amount, 2) != amount)
            throw new WorkflowError("Use at most two decimal places.");
        var type = a.Product.ProductType;
        a.Purpose = type == ProductType.Card ? null : fields.Purpose?.Trim();
        a.Occupation = type == ProductType.Savings ? fields.Occupation?.Trim() : null;
        a.EmploymentType = type == ProductType.Card ? fields.EmploymentType?.Trim() : null;
        a.Amount = type == ProductType.Savings ? null : fields.Amount;
        a.TenureMonths = type == ProductType.Loan ? fields.TenureMonths : null;
        await SaveAsync(a, request.Version);
    }

    public Task SubmitAsync(BankingApplication a, Guid version)
    {
        RequireEditable(a);
        var c = a.Customer;
        if (new[] { c.FullName, c.PhoneNumber, c.City, c.Address, c.PostalCode }.Any(string.IsNullOrWhiteSpace))
            throw new WorkflowError("Complete all profile fields before submitting.");
        var hasRequiredFields = a.Product.ProductType switch
        {
            ProductType.Savings => !string.IsNullOrWhiteSpace(a.Purpose) && !string.IsNullOrWhiteSpace(a.Occupation),
            ProductType.Card => !string.IsNullOrWhiteSpace(a.EmploymentType) && a.Amount > 0,
            ProductType.Loan => !string.IsNullOrWhiteSpace(a.Purpose) && a.Amount > 0 && a.TenureMonths > 0,
            _ => false
        };
        if (!hasRequiredFields) throw new WorkflowError("Save all product fields before submitting.");
        if (!a.Product.RequiredDocuments.All(type => a.Documents.Any(d =>
            d.DocumentType == type && d.VerificationStatus != VerificationStatus.Rejected)))
            throw new WorkflowError("Upload all required proofs and replace rejected files.");
        a.SubmittedAtUtc = DateTime.UtcNow;
        a.ReviewingOfficerId = null;
        return TransitionAsync(a, version, Submitted, a.CustomerId,
            a.Status == Draft ? "Application submitted" : "Corrections resubmitted");
    }

    public Task ReviewAsync(BankingApplication a, Guid version, string officerId)
    {
        if (a.Status != Submitted) throw new WorkflowError("Only submitted applications can enter review.", 409);
        a.ReviewingOfficerId = officerId;
        return TransitionAsync(a, version, UnderReview, officerId, "Review started");
    }

    public async Task DecideAsync(BankingApplication a, DecisionRequest request, ApplicationStatus decision, string officerId)
    {
        if (a.Status != UnderReview || decision is not (Approved or Rejected or NeedsCorrection))
            throw new WorkflowError("Begin review before making a decision.", 409);
        if (decision != Approved && string.IsNullOrWhiteSpace(request.Reason))
            throw new WorkflowError("Explain the rejection or requested correction.");
        if (decision == Approved && !a.Product.RequiredDocuments.All(type =>
            a.Documents.Any(d => d.DocumentType == type && d.VerificationStatus == VerificationStatus.Verified)))
            throw new WorkflowError("Verify all required documents before approval.");
        a.ReviewingOfficerId = officerId;
        var reason = string.IsNullOrWhiteSpace(request.Reason) ? "Application approved" : request.Reason.Trim();
        await TransitionAsync(a, request.Version, decision, officerId, reason);
        await events.PublishAsync();
    }

    private Task TransitionAsync(BankingApplication a, Guid version, ApplicationStatus next, string actor, string reason)
    {
        var now = DateTime.UtcNow;
        a.History.Add(new ApplicationStatusHistory
        {
            PreviousStatus = a.Status, NewStatus = next, ChangedByUserId = actor, ChangedAtUtc = now, Reason = reason
        });
        a.Status = next;
        a.DecisionReason = next is Approved or Rejected or NeedsCorrection ? reason : null;
        if (next != UnderReview)
        {
            var title = next == NeedsCorrection ? "Correction requested" : $"Application {next.ToString().ToLowerInvariant()}";
            db.Notifications.Add(new Notification
            {
                UserId = a.CustomerId, RelatedApplicationId = a.Id, Title = title,
                Message = $"{a.Reference} — {reason}", NotificationType = next, CreatedAtUtc = now
            });
        }
        return SaveAsync(a, version);
    }

    public async Task SaveAsync(BankingApplication application, Guid version)
    {
        // Check the browser's version here. EF checks the loaded version again at commit.
        if (application.Version != version) throw new WorkflowError("Stale application. Refresh and retry.", 409);
        application.Version = Guid.NewGuid();
        application.UpdatedAtUtc = DateTime.UtcNow;
        // A single SaveChanges transaction includes documents, audit events and inbox rows.
        await db.SaveChangesAsync();
    }
}
