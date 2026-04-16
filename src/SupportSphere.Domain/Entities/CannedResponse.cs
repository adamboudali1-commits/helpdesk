using System.ComponentModel.DataAnnotations;
using SupportSphere.Domain.Common;

namespace SupportSphere.Domain.Entities;

public class CannedResponse : BaseEntity
{
    [MaxLength(150)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(60)]
    public string Shortcut { get; set; } = string.Empty;

    [MaxLength(4000)]
    public string Body { get; set; } = string.Empty;

    public Guid CreatedByUserId { get; set; }
    public bool IsShared { get; set; }
}
