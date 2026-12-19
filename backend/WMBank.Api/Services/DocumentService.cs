using WMBank.Api.DTOs;
using WMBank.Api.Interfaces;
using WMBank.Api.Models;

namespace WMBank.Api.Services;

public sealed class DocumentService(IFileStorage storage, ApplicationWorkflow workflow,
    IConfiguration config, ILogger<DocumentService> logger)
{
    private static async Task<string> ValidateAsync(IFormFile file)
    {
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        (string type, byte[] signature) = extension switch
        {
            ".pdf" => ("application/pdf", "%PDF-"u8.ToArray()),
            ".png" => ("image/png", new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            ".jpg" or ".jpeg" => ("image/jpeg", new byte[] { 255, 216, 255 }),
            _ => throw new WorkflowError("Only PDF, PNG or JPEG files are allowed.")
        };
        if (file.ContentType != type || file.Length <= signature.Length)
            throw new WorkflowError("File type or length is invalid.");
        await using var input = file.OpenReadStream();
        var header = new byte[signature.Length];
        await input.ReadExactlyAsync(header);
        if (!header.SequenceEqual(signature)) throw new WorkflowError("File signature does not match its type.");
        return extension;
    }

    public async Task UploadAsync(BankingApplication a, DocumentType type, Guid version, IFormFile file)
    {
        ApplicationWorkflow.RequireEditable(a);
        if (!a.Product.RequiredDocuments.Contains(type)) throw new WorkflowError("Unexpected document type.");
        if (file.Length > config.GetValue("Storage:MaxBytes", 5242880))
            throw new WorkflowError("File exceeds the upload limit.", 413);
        var extension = await ValidateAsync(file);
        var doc = a.Documents.SingleOrDefault(d => d.DocumentType == type);
        var previousKey = doc?.StorageKey;
        if (doc is null)
        {
            doc = new KycDocument { DocumentType = type };
            a.Documents.Add(doc);
        }

        doc.StorageKey = Guid.NewGuid().ToString("N");
        doc.FileName = type + extension;
        doc.ContentType = file.ContentType;
        doc.Size = file.Length;
        doc.UploadedAtUtc = DateTime.UtcNow;
        doc.VerificationStatus = VerificationStatus.Pending;
        doc.VerifiedAtUtc = null;
        doc.VerifiedByUserId = null;
        doc.Remarks = null;

        await using var input = file.OpenReadStream();
        await storage.WriteAsync(doc.StorageKey, input);
        try
        {
            await workflow.SaveAsync(a, version);
        }
        catch
        {
            await CleanupAsync(doc.StorageKey);
            throw;
        }
        // The old file remains valid until its replacement commits.
        if (previousKey != null) await CleanupAsync(previousKey);
    }

    private async Task CleanupAsync(string key)
    {
        try { await storage.DeleteAsync(key); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("Private file cleanup failed. Reconcile storage with document records.");
        }
    }

    public Task VerifyAsync(BankingApplication a, Guid id, DecisionRequest request, string officer, bool accepted)
    {
        if (a.Status != ApplicationStatus.UnderReview) throw new WorkflowError("Review is not active.", 409);
        var doc = a.Documents.SingleOrDefault(d => d.Id == id) ?? throw new WorkflowError("Document not found.", 404);
        if (doc.VerificationStatus != VerificationStatus.Pending)
            throw new WorkflowError("This proof has already been reviewed.", 409);
        if (!accepted && string.IsNullOrWhiteSpace(request.Reason)) throw new WorkflowError("Provide rejection remarks.");
        doc.VerificationStatus = accepted ? VerificationStatus.Verified : VerificationStatus.Rejected;
        doc.VerifiedByUserId = officer;
        doc.VerifiedAtUtc = DateTime.UtcNow;
        doc.Remarks = request.Reason?.Trim();
        return workflow.SaveAsync(a, request.Version);
    }
}
