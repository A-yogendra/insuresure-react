using System.ComponentModel.DataAnnotations;

namespace InsureSure.Core.Entities;

public class AuditLog
{
    [Key]
    public long LogId { get; set; }

    [MaxLength(450)]
    public string? UserId { get; set; }

    [Required, MaxLength(60)]
    public string Action { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string EntityName { get; set; } = string.Empty;

    [MaxLength(60)]
    public string? EntityId { get; set; }

    public DateTime Timestamp { get; set; }

    public string? Details { get; set; }
}
