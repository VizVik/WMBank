using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using WMBank.Api.Data;
using WMBank.Api.Models;

namespace WMBank.Api.Services;

public sealed class IdentitySetup(ApplicationDbContext db, RoleManager<IdentityRole> roles,
    UserManager<ApplicationUser> users, IConfiguration config, IWebHostEnvironment environment)
{
    public async Task InitializeAsync()
    {
        // Keep liveness available during an outage. Restart after connectivity returns.
        if (!await db.Database.CanConnectAsync()) return;

        foreach (var role in new[] { Roles.Customer, Roles.BankingOfficer, Roles.SupportAgent })
        {
            if (!await roles.RoleExistsAsync(role))
                EnsureSuccess(await roles.CreateAsync(new IdentityRole(role)));
        }

        if (environment.IsDevelopment())
        {
            await ProvisionAsync(Roles.BankingOfficer);
            await ProvisionAsync(Roles.SupportAgent);
        }
    }

    private async Task ProvisionAsync(string role)
    {
        var settings = config.GetSection($"Demo:{role}");
        var email = settings["Email"]?.Trim();
        var password = settings["Password"];
        if (email is null && password is null) return;
        await ProvisionStaffAsync(role, email, password);
    }

    public async Task ProvisionStaffAsync(string role, string? email, string? password)
    {
        if (role is not (Roles.BankingOfficer or Roles.SupportAgent))
            throw new InvalidOperationException("Expected BankingOfficer or SupportAgent.");
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException($"Set both email and password for {role}.");
        if (password.Length > 128 || email.Length > 254 || !new EmailAddressAttribute().IsValid(email))
            throw new InvalidOperationException($"Use a valid email up to 254 characters and password up to 128 characters.");

        var existing = await users.FindByEmailAsync(email);
        if (existing is not null)
        {
            // Never promote a public registration that claimed a demo email.
            if (!await users.IsInRoleAsync(existing, role))
                throw new InvalidOperationException($"Staff {role} email is already taken.");
            return;
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        var user = new ApplicationUser { Email = email, UserName = email };
        EnsureSuccess(await users.CreateAsync(user, password), $"create {role}");
        EnsureSuccess(await users.AddToRoleAsync(user, role), $"assign {role}");
        await transaction.CommitAsync();
    }

    private void EnsureSuccess(IdentityResult result, string operation = "create role")
    {
        if (result.Succeeded) return;
        if (!environment.IsDevelopment())
            throw new InvalidOperationException("Identity setup failed.");

        // Identity descriptions can echo email addresses. Only expose fixed policy messages.
        var errors = result.Errors.Select(error => error.Code switch
        {
            "PasswordTooShort" or "PasswordRequiresDigit" or "PasswordRequiresLower"
                or "PasswordRequiresUpper" or "PasswordRequiresNonAlphanumeric"
                or "PasswordRequiresUniqueChars" => $"{error.Code} ({error.Description})",
            "DuplicateEmail" or "DuplicateUserName" => $"{error.Code} (account already exists)",
            "InvalidEmail" or "InvalidUserName" => $"{error.Code} (check address format)",
            _ => error.Code
        });
        throw new InvalidOperationException($"Identity setup failed to {operation}. {string.Join(", ", errors)}");
    }
}
