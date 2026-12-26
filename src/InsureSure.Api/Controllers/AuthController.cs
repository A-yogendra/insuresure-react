using InsureSure.Api.Contracts;
using InsureSure.Api.Infrastructure;
using InsureSure.Core.Entities;
using InsureSure.Infrastructure.Data;
using InsureSure.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace InsureSure.Api.Controllers;

[ApiController, Route("api/auth")]
public class AuthController(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn, AppDbContext db, TokenService tokens, CurrentUser current) : ControllerBase
{
    [HttpPost("login"), AllowAnonymous]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest req)
    {
        var user = await users.FindByEmailAsync(req.Email.Trim());
        if (user == null) throw new BadRequestException("Invalid email or password.");
        var result = await signIn.CheckPasswordSignInAsync(user, req.Password, lockoutOnFailure: true);
        if (result.IsLockedOut) throw new BadRequestException("Too many attempts. The account is locked for a few minutes.");
        if (!result.Succeeded) throw new BadRequestException("Invalid email or password.");
        return await IssueAsync(user);
    }

    [HttpPost("register"), AllowAnonymous]
    public async Task<ActionResult<AuthResponse>> Register(RegisterRequest req)
    {
        if (req.DateOfBirth > DateOnly.FromDateTime(DateTime.Today).AddYears(-18))
            throw new BadRequestException("You must be at least 18 to create an account.");
        var user = new ApplicationUser { UserName = req.Email.Trim(), Email = req.Email.Trim(), DisplayName = req.FullName.Trim(), EmailConfirmed = true };
        var created = await users.CreateAsync(user, req.Password);
        if (!created.Succeeded) throw new BadRequestException(created.Errors.Select(e => e.Description));
        await users.AddToRoleAsync(user, AppRoles.Customer);
        db.Customers.Add(new Customer
        {
            UserId = user.Id, FullName = req.FullName.Trim(), DateOfBirth = req.DateOfBirth, Gender = req.Gender, Phone = req.Phone,
            Email = user.Email!, AddressLine = req.AddressLine, City = req.City, CreatedOn = DateTime.Now
        });
        await db.SaveChangesAsync();
        return await IssueAsync(user);
    }

    [HttpGet("me"), Authorize]
    public async Task<ActionResult<UserDto>> Me()
    {
        var user = await users.FindByIdAsync(current.Id) ?? throw new UnauthorizedAccessException();
        return new UserDto(user.Id, user.DisplayName ?? user.Email!, user.Email!, current.Role);
    }

    private async Task<AuthResponse> IssueAsync(ApplicationUser user)
    {
        var roles = await users.GetRolesAsync(user);
        var role = roles.Contains(AppRoles.Admin) ? AppRoles.Admin : roles.Contains(AppRoles.Officer) ? AppRoles.Officer : AppRoles.Customer;
        var (token, expires) = tokens.Create(user, role);
        return new AuthResponse(token, expires, new UserDto(user.Id, user.DisplayName ?? user.Email!, user.Email!, role));
    }
}
