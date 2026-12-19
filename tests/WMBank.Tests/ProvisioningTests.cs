using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Identity;
using WMBank.Api.Models;
using WMBank.Api.Services;

namespace WMBank.Tests;

public class ProvisioningTests(AuthDatabase fixture) : IClassFixture<AuthDatabase>
{
    [Fact]
    public async Task ProvisioningIsRepeatableAndCannotPromoteCustomers()
    {
        using var scope = fixture.Factory.Services.CreateScope();
        var services = scope.ServiceProvider;
        var setup = services.GetRequiredService<IdentitySetup>();
        await setup.InitializeAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            setup.ProvisionStaffAsync(Roles.Customer, "invalid@example.test", fixture.Password));
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.Single(await users.GetUsersInRoleAsync(Roles.BankingOfficer));
        Assert.Single(await users.GetUsersInRoleAsync(Roles.SupportAgent));

        var email = "claimed@example.test";
        var config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        config["Demo:BankingOfficer:Email"] = email;
        config["Demo:BankingOfficer:Password"] = "short";
        var custom = ActivatorUtilities.CreateInstance<IdentitySetup>(services, config);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(custom.InitializeAsync);
        Assert.Contains("PasswordTooShort", error.Message);
        Assert.Contains("PasswordRequiresDigit", error.Message);
        Assert.DoesNotContain(email, error.Message);
        Assert.DoesNotContain("short", error.Message);

        var customer = new ApplicationUser { UserName = email, Email = email };
        Assert.True((await users.CreateAsync(customer, fixture.Password)).Succeeded);
        Assert.True((await users.AddToRoleAsync(customer, Roles.Customer)).Succeeded);
        config["Demo:BankingOfficer:Password"] = fixture.Password;
        await Assert.ThrowsAsync<InvalidOperationException>(custom.InitializeAsync);
        Assert.False(await users.IsInRoleAsync(customer, Roles.BankingOfficer));
    }
}
