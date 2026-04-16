using System.ComponentModel.DataAnnotations;
using SupportSphere.Domain.Common;

namespace SupportSphere.Domain.Entities;

public class Macro : BaseEntity
{
    [MaxLength(120)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    [MaxLength(4000)]
    public string JsonActions { get; set; } = "[]";

    public Guid CreatedByUserId { get; set; }
    public bool IsShared { get; set; }
}
