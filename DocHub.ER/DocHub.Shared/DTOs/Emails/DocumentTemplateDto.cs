using System;
using System.ComponentModel.DataAnnotations;

namespace DocHub.Shared.DTOs.Emails
{
    public class DocumentTemplateDto
    {
        [Required]
        public string Id { get; set; } = string.Empty;
        
        [Required]
        public string Name { get; set; } = string.Empty;
        
        [Required]
        public string Type { get; set; } = string.Empty;
        
        public string? Category { get; set; }
        
        public string? TabId { get; set; }
        
        [Required]
        public string FileId { get; set; } = string.Empty;
        
        public string? FileName { get; set; }
        
        public string? Placeholders { get; set; }
        
        public bool IsActive { get; set; }
        
        [Required]
        public DateTime CreatedAt { get; set; }
        
        [Required]
        public DateTime UpdatedAt { get; set; }
    }
}
