using Microsoft.AspNetCore.Identity;

namespace InsureSure.Infrastructure.Identity;

public class ApplicationUser : IdentityUser
{
    public string? DisplayName { get; set; }
}

public static class AppRoles
{
    public const string Customer = "Customer";
    public const string Officer = "Officer";
    public const string Admin = "Admin";

    public static readonly string[] All = { Customer, Officer, Admin };
}
