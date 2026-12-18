using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WMBank.Api.Data;
using WMBank.Api.DTOs;
using WMBank.Api.Models;

namespace WMBank.Api.Controllers;

[ApiController]
[Authorize(Roles = Roles.Customer)]
[Route("api/profile")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ProfileController(ApplicationDbContext db, UserManager<ApplicationUser> users)
    : ControllerBase
{
    private IQueryable<CustomerProfile> OwnProfile()
    {
        // Role checks alone would still let one customer access another customer's row.
        var userId = users.GetUserId(User);
        return db.CustomerProfiles.Where(p => p.UserId == userId);
    }

    [HttpGet]
    public async Task<ActionResult<ProfileResponse>> Get()
    {
        var profile = await OwnProfile().Select(p => new ProfileResponse(p.User.Email!,
            p.FullName, p.PhoneNumber, p.Address, p.City, p.PostalCode)).SingleOrDefaultAsync();
        if (profile is null) return NotFound();
        return profile;
    }

    [HttpPut]
    public async Task<IActionResult> Update(ProfileUpdate request)
    {
        var profile = await OwnProfile().SingleOrDefaultAsync();
        if (profile is null) return NotFound();

        profile.FullName = request.FullName.Trim();
        profile.PhoneNumber = request.PhoneNumber?.Trim();
        profile.Address = request.Address?.Trim();
        profile.City = request.City?.Trim();
        profile.PostalCode = request.PostalCode?.Trim();
        profile.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return NoContent();
    }
}
