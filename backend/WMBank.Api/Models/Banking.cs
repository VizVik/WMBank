using Microsoft.EntityFrameworkCore;

namespace WMBank.Api.Models;

// These numeric values are persisted in PostgreSQL.
public enum ApplicationStatus { Draft = 0, Submitted = 1, UnderReview = 2, NeedsCorrection = 3, Approved = 4, Rejected = 5 }
public enum DocumentType { IdentityProof = 0, AddressProof = 1 }
public enum VerificationStatus { Pending = 0, Verified = 1, Rejected = 2 }
public enum ProductType { Savings = 0, Card = 1, Loan = 2 }

public sealed class BankingProduct
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Description { get; set; }
    public ProductType ProductType { get; set; }
    public bool IsActive { get; set; } = true;
    public DocumentType[] RequiredDocuments { get; set; } = [DocumentType.IdentityProof, DocumentType.AddressProof];
}

[Index(nameof(Reference), IsUnique = true)]
[Index(nameof(CustomerId), nameof(UpdatedAtUtc))]
[Index(nameof(Status), nameof(UpdatedAtUtc))]
public sealed class BankingApplication
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Reference { get; set; } = "WM-" + Guid.NewGuid().ToString("N")[..14].ToUpperInvariant();
    public required string CustomerId { get; set; }
    public CustomerProfile Customer { get; set; } = null!;
    public int ProductId { get; set; }
    public BankingProduct Product { get; set; } = null!;
    public ApplicationStatus Status { get; set; }
    public string? Purpose { get; set; }
    public string? Occupation { get; set; }
    public string? EmploymentType { get; set; }
    [Precision(14, 2)] public decimal? Amount { get; set; }
    public int? TenureMonths { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? SubmittedAtUtc { get; set; }
    public string? ReviewingOfficerId { get; set; }
    public string? DecisionReason { get; set; }
    [System.ComponentModel.DataAnnotations.ConcurrencyCheck]
    public Guid Version { get; set; } = Guid.NewGuid();
    public List<KycDocument> Documents { get; } = [];
    public List<ApplicationStatusHistory> History { get; } = [];
}

[Index(nameof(ApplicationId), nameof(DocumentType), IsUnique = true)]
public sealed class KycDocument
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public DocumentType DocumentType { get; set; }
    public string StorageKey { get; set; } = "";
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long Size { get; set; }
    public VerificationStatus VerificationStatus { get; set; }
    public DateTime UploadedAtUtc { get; set; }
    public string? VerifiedByUserId { get; set; }
    public DateTime? VerifiedAtUtc { get; set; }
    public string? Remarks { get; set; }
}

public sealed class ApplicationStatusHistory
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public ApplicationStatus? PreviousStatus { get; set; }
    public ApplicationStatus NewStatus { get; set; }
    public required string ChangedByUserId { get; set; }
    public DateTime ChangedAtUtc { get; set; }
    public required string Reason { get; set; }
}

[Index(nameof(UserId), nameof(CreatedAtUtc))]
public sealed class Notification
{
    public Guid Id { get; set; }
    public required string UserId { get; set; }
    public Guid RelatedApplicationId { get; set; }
    public required string Title { get; set; }
    public required string Message { get; set; }
    public ApplicationStatus NotificationType { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ReadAtUtc { get; set; }
}
