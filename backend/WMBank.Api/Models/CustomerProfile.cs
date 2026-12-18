using System.ComponentModel.DataAnnotations;

namespace WMBank.Api.Models;

public sealed class CustomerProfile
{
    [Key]
    public required string UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    [MaxLength(100)] public required string FullName { get; set; }
    [MaxLength(24)] public string? PhoneNumber { get; set; }
    [MaxLength(200)] public string? Address { get; set; }
    [MaxLength(80)] public string? City { get; set; }
    [MaxLength(16)] public string? PostalCode { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
