using System.ComponentModel.DataAnnotations;
using InsureSure.Core.Enums;

namespace InsureSure.Core.Entities;

public class Customer
{
    public int CustomerId { get; set; }

    /// <summary>FK to AspNetUsers.Id (nvarchar(450)), unique.</summary>
    [Required, MaxLength(450)]
    public string UserId { get; set; } = string.Empty;

    [Required, MaxLength(150)]
    public string FullName { get; set; } = string.Empty;

    public DateOnly DateOfBirth { get; set; }
    public Gender Gender { get; set; }

    [MaxLength(20)]
    public string? Phone { get; set; }

    [Required, MaxLength(256), EmailAddress]
    public string Email { get; set; } = string.Empty;

    [MaxLength(250)]
    public string? AddressLine { get; set; }

    [MaxLength(100)]
    public string? City { get; set; }

    public DateTime CreatedOn { get; set; }

    public ICollection<Policy> Policies { get; set; } = new List<Policy>();
}
