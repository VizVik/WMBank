using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using WMBank.Api.Data;
using WMBank.Api.DTOs;
using WMBank.Api.Models;

namespace WMBank.Api.Services;

public sealed class CustomerRegistration(ApplicationDbContext db, UserManager<ApplicationUser> users)
{
    public async Task<IdentityResult> RegisterAsync(RegisterRequest request)
    {
        var email = request.Email.Trim();
        var user = new ApplicationUser { UserName = email, Email = email };

        // Identity saves internally. One transaction also covers the role and profile.
        await using var transaction = await db.Database.BeginTransactionAsync();
        IdentityResult created;
        try
        {
            created = await users.CreateAsync(user, request.Password);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "UserNameIndex" })
        {
            // Concurrent registrations can pass the initial uniqueness check.
            return IdentityResult.Failed(new IdentityError { Code = "DuplicateEmail" });
        }

        if (!created.Succeeded) return created;
        var assigned = await users.AddToRoleAsync(user, Roles.Customer);
        if (!assigned.Succeeded)
            throw new InvalidOperationException("Customer role assignment failed.");

        var now = DateTime.UtcNow;
        db.CustomerProfiles.Add(new CustomerProfile
        {
            UserId = user.Id,
            FullName = request.FullName.Trim(),
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return IdentityResult.Success;
    }
}
