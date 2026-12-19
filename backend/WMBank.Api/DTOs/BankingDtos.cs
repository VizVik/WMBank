using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using WMBank.Api.Models;

namespace WMBank.Api.DTOs;

public record ProductDto(int Id, string Name, string Description, ProductType ProductType, DocumentType[] RequiredDocuments);
public record NewDraft(int ProductId);
public record VersionRequest(Guid Version);
public record DecisionRequest(Guid Version, [MaxLength(500)] string? Reason);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record ApplicationFields([MaxLength(180)] string? Purpose, [MaxLength(80)] string? Occupation,
    [MaxLength(80)] string? EmploymentType, [Range(1, 1000000)] decimal? Amount,
    [Range(1, 60)] int? TenureMonths);
public record EditDraft(Guid Version, [Required] ApplicationFields Fields);
public record SummaryDto(Guid Id, string Reference, string Product, ApplicationStatus Status, DateTime UpdatedAtUtc);
public record HistoryDto(ApplicationStatus? PreviousStatus, ApplicationStatus NewStatus, DateTime ChangedAtUtc, string Reason);
public record DocumentDto(Guid Id, DocumentType DocumentType, string FileName, long Size,
    VerificationStatus VerificationStatus, DateTime UploadedAtUtc, string? Remarks);
public record DetailDto(Guid Id, string Reference, ProductDto Product, ApplicationStatus Status, Guid Version,
    ApplicationFields Fields, ProfileResponse Customer, DateTime CreatedAtUtc, DateTime? SubmittedAtUtc,
    string? DecisionReason, DocumentDto[] Documents, HistoryDto[] History);
public record NotificationDto(Guid Id, Guid RelatedApplicationId, string Title, string Message,
    ApplicationStatus NotificationType, DateTime CreatedAtUtc, DateTime? ReadAtUtc);
