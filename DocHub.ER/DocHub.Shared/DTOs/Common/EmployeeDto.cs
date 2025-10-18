using System.Text.Json.Serialization;
using System.ComponentModel.DataAnnotations;

namespace DocHub.Shared.DTOs.Common;

public class EmployeeDto
{
    [JsonPropertyName("id")]
    [Required]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("employeeId")]
    [Required]
    public string EmployeeId { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    [Required]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("firstName")]
    [Required]
    public string FirstName { get; set; } = string.Empty;

    [JsonPropertyName("lastName")]
    [Required]
    public string LastName { get; set; } = string.Empty;

    [JsonPropertyName("email")]
    public string? Email { get; set; }

    [JsonPropertyName("phone")]
    public string? Phone { get; set; }

    [JsonPropertyName("department")]
    public string? Department { get; set; }

    [JsonPropertyName("position")]
    public string? Position { get; set; }

    [JsonPropertyName("hireDate")]
    public DateTime? HireDate { get; set; }

    [JsonPropertyName("isActive")]
    public bool IsActive { get; set; } = true;

    // Dynamic fields - this will contain all the tab-specific fields
    [JsonPropertyName("dynamicFields")]
    public Dictionary<string, object> DynamicFields { get; set; } = new Dictionary<string, object>();
}
