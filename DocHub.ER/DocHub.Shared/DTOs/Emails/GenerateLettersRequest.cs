using DocHub.Shared.DTOs.Tabs;
using DocHub.Shared.DTOs.Common;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace DocHub.Shared.DTOs.Emails
{
    public class GenerateLettersRequest
    {
        public required DynamicTabDto TabDto { get; set; }
        public required List<EmployeeDto> Employees { get; set; }
        public required List<DocumentTemplateDto> Templates { get; set; }
        public string? SignaturePath { get; set; }
        public Dictionary<string, object>? EmployeeData { get; set; }
    }

    public class GeneratePreviewRequest
    {
        [Required]
        public DynamicTabDto TabDto { get; set; } = null!;
        
        [Required]
        public EmployeeDto Employee { get; set; } = null!;
        
        [Required]
        public DocumentTemplateDto Template { get; set; } = null!;
        
        public string? SignaturePath { get; set; }
        public Dictionary<string, object>? EmployeeData { get; set; }
    }
}
