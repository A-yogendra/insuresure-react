using System.ComponentModel.DataAnnotations;

namespace InsureSure.Core.Entities;

public class NonPayableItem
{
    [Key]
    public int ItemId { get; set; }

    [Required, MaxLength(150), Display(Name = "Item name")]
    public string ItemName { get; set; } = string.Empty;

    [MaxLength(60)]
    public string? Category { get; set; }
}
