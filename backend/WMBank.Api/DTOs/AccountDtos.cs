using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace WMBank.Api.DTOs;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RegisterRequest(
    [Required, MaxLength(100)] string FullName,
    [Required, EmailAddress, MaxLength(254)] string Email,
    [Required, StringLength(128, MinimumLength = 12)] string Password);

public sealed record LoginRequest(
    [Required, EmailAddress, MaxLength(254)] string Email,
    [Required, MaxLength(128)] string Password);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ProfileUpdate(
    [Required, MaxLength(100)] string FullName,
    [Phone, MaxLength(24)] string? PhoneNumber,
    [MaxLength(200)] string? Address,
    [MaxLength(80)] string? City,
    [MaxLength(16), RegularExpression(@"[\p{L}\d][\p{L}\d -]*")] string? PostalCode);

public sealed record SessionResponse(string Email, string Role);
public sealed record ProfileResponse(string Email, string FullName, string? PhoneNumber,
    string? Address, string? City, string? PostalCode);
public sealed record CsrfResponse(string Token);
