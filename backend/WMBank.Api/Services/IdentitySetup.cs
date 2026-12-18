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
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException($"Set both email and password for {role}.");

        var existing = await users.FindByEmailAsync(email);
        if (existing is not null)
        {
            // Never promote a public registration that claimed a demo email.
            if (!await users.IsInRoleAsync(existing, role))
                throw new InvalidOperationException($"Demo {role} email is already taken.");
            return;
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        var user = new ApplicationUser { Email = email, UserName = email };
        EnsureSuccess(await users.CreateAsync(user, password));
        EnsureSuccess(await users.AddToRoleAsync(user, role));
        await transaction.CommitAsync();
    }

    private static void EnsureSuccess(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException("Identity setup failed. Check demo credentials and password policy.");
    }
}
