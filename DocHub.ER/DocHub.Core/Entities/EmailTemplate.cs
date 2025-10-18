using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DocHub.Core.Entities;

[Table("EmailTemplates")]
public class EmailTemplate
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();
    
    [Required]
    public Guid LetterTypeDefinitionId { get; set; }
    
    [MaxLength(100)]
    public string? TabId { get; set; }
    
    [Required]
    [MaxLength(500)]
    public string Subject { get; set; } = string.Empty;
    
    [Required]
    [Column(TypeName = "nvarchar(max)")]
    public string Content { get; set; } = string.Empty;
    
    [Column(TypeName = "nvarchar(max)")]
    public string? Attachments { get; set; }
    
    [Column(TypeName = "nvarchar(max)")]
    public string? TrackingOptions { get; set; }
    
    public bool IsActive { get; set; } = true;
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    
    [Required]
    public Guid CreatedBy { get; set; }
    
    // Navigation property
    [ForeignKey("LetterTypeDefinitionId")]
    public virtual LetterTypeDefinition? LetterTypeDefinition { get; set; }
}
