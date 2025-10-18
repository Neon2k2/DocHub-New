using DocHub.Core.Entities;
using DocHub.Core.Interfaces;
using DocHub.Core.Interfaces.Repositories;
using DocHub.Shared.DTOs.Tabs;
using DocHub.Shared.DTOs.Common;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using System.Text.Json.Serialization;
using DocHub.Infrastructure.Data;

namespace DocHub.Application.Services;

public class TabManagementService : ITabManagementService
{
    private readonly ILetterTypeDefinitionRepository _letterTypeRepository;
    private readonly IDynamicFieldRepository _dynamicFieldRepository;
    private readonly ITableSchemaRepository _tableSchemaRepository;
    private readonly ILogger<TabManagementService> _logger;
    private readonly ILoggerFactory _loggerFactory;
    private readonly IDynamicTableService _dynamicTableService;
    private readonly DocHubDbContext _context;

    public TabManagementService(
        ILetterTypeDefinitionRepository letterTypeRepository,
        IDynamicFieldRepository dynamicFieldRepository,
        ITableSchemaRepository tableSchemaRepository,
        ILogger<TabManagementService> logger,
        ILoggerFactory loggerFactory,
        IDynamicTableService dynamicTableService,
        DocHubDbContext context)
    {
        _letterTypeRepository = letterTypeRepository;
        _dynamicFieldRepository = dynamicFieldRepository;
        _tableSchemaRepository = tableSchemaRepository;
        _logger = logger;
        _loggerFactory = loggerFactory;
        _dynamicTableService = dynamicTableService;
        _context = context;
    }

    public async Task<LetterTypeDefinitionDto> CreateLetterTypeAsync(CreateLetterTypeRequest request, string userId)
    {
        try
        {
            _logger.LogInformation("🔄 [TAB-SERVICE] Starting CreateLetterTypeAsync");
            _logger.LogInformation("📋 [TAB-SERVICE] Request details - TypeKey: {TypeKey}, DisplayName: {DisplayName}, UserId: {UserId}", 
                request.TypeKey, request.DisplayName, userId);

            // Check if a tab with this TypeKey already exists
            _logger.LogInformation("🔍 [TAB-SERVICE] Checking if tab with TypeKey '{TypeKey}' already exists...", request.TypeKey);
            var existingTab = await _letterTypeRepository.GetByTypeKeyAsync(request.TypeKey);
            if (existingTab != null)
            {
                _logger.LogWarning("⚠️ [TAB-SERVICE] Tab with TypeKey '{TypeKey}' already exists with ID: {Id}", 
                    request.TypeKey, existingTab.Id);
                throw new InvalidOperationException($"A tab with the key '{request.TypeKey}' already exists. Please use a different key.");
            }
            _logger.LogInformation("✅ [TAB-SERVICE] No existing tab found with TypeKey '{TypeKey}'", request.TypeKey);

            _logger.LogInformation("🏗️ [TAB-SERVICE] Creating LetterTypeDefinition entity...");
            var letterType = new LetterTypeDefinition
            {
                TypeKey = request.TypeKey,
                DisplayName = request.DisplayName,
                Description = request.Description,
                DataSourceType = request.DataSourceType,
                Department = request.Department,
                FieldConfiguration = request.FieldConfiguration,
                TableSchema = request.TableSchema,
                IsActive = true
            };
            _logger.LogInformation("✅ [TAB-SERVICE] LetterTypeDefinition entity created with ID: {Id}", letterType.Id);

            _logger.LogInformation("💾 [TAB-SERVICE] Adding letter type to repository...");
            await _letterTypeRepository.AddAsync(letterType);
            _logger.LogInformation("✅ [TAB-SERVICE] Letter type added to repository");

            _logger.LogInformation("💾 [TAB-SERVICE] Saving changes to database...");
            await _context.SaveChangesAsync();
            _logger.LogInformation("✅ [TAB-SERVICE] Changes saved to database successfully");

            // Create dynamic fields if provided
            List<CreateDynamicFieldRequest> fieldsToCreate = new List<CreateDynamicFieldRequest>();
            
            // First, try to get fields from request.Fields
            if (request.Fields != null && request.Fields.Any())
            {
                _logger.LogInformation("🔧 [TAB-SERVICE] Using fields from request.Fields: {FieldCount}", request.Fields.Count);
                // Set the LetterTypeDefinitionId for all fields
                foreach (var field in request.Fields)
                {
                    field.LetterTypeDefinitionId = letterType.Id;
                }
                fieldsToCreate.AddRange(request.Fields);
            }
            // If no fields in request.Fields, try to parse from FieldConfiguration JSON
            else if (!string.IsNullOrEmpty(request.FieldConfiguration))
            {
                _logger.LogInformation("🔧 [TAB-SERVICE] Parsing fields from FieldConfiguration JSON...");
                try
                {
                    var fieldConfig = JsonSerializer.Deserialize<FieldConfigurationDto>(request.FieldConfiguration);
                    if (fieldConfig?.Fields != null && fieldConfig.Fields.Any())
                    {
                        _logger.LogInformation("🔧 [TAB-SERVICE] Parsed {FieldCount} fields from FieldConfiguration", fieldConfig.Fields.Count);
                        fieldsToCreate.AddRange(fieldConfig.Fields.Select(f => new CreateDynamicFieldRequest
                        {
                            LetterTypeDefinitionId = letterType.Id,
                            FieldKey = f.FieldKey,
                            FieldName = f.FieldName,
                            DisplayName = f.DisplayName,
                            FieldType = "Text", // Always Text type for simplicity
                            IsRequired = f.IsRequired,
                            OrderIndex = f.Order
                        }));
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "❌ [TAB-SERVICE] Error parsing FieldConfiguration JSON: {Message}", ex.Message);
                }
            }

            if (fieldsToCreate.Any())
            {
                _logger.LogInformation("🔧 [TAB-SERVICE] Creating {FieldCount} dynamic fields...", fieldsToCreate.Count);
                foreach (var fieldRequest in fieldsToCreate)
                {
                    _logger.LogInformation("🏗️ [TAB-SERVICE] Creating field: {FieldKey} ({FieldType})", 
                        fieldRequest.FieldKey, fieldRequest.FieldType);
                    
                    var field = new DynamicField
                    {
                        LetterTypeDefinitionId = letterType.Id,
                        FieldKey = fieldRequest.FieldKey,
                        FieldName = fieldRequest.FieldName,
                        DisplayName = fieldRequest.DisplayName,
                        FieldType = "Text", // Always Text type for simplicity
                        IsRequired = fieldRequest.IsRequired,
                        ValidationRules = fieldRequest.ValidationRules,
                        DefaultValue = fieldRequest.DefaultValue,
                        OrderIndex = fieldRequest.OrderIndex
                    };

                    await _dynamicFieldRepository.AddAsync(field);
                    _logger.LogInformation("✅ [TAB-SERVICE] Field created: {FieldKey}", fieldRequest.FieldKey);
                }

                _logger.LogInformation("💾 [TAB-SERVICE] Saving field changes to database...");
                await _context.SaveChangesAsync();
                _logger.LogInformation("✅ [TAB-SERVICE] Field changes saved successfully");

                // Create dynamic table based on the fields
                _logger.LogInformation("🏗️ [TAB-SERVICE] Creating dynamic table for tab: {DisplayName}", letterType.DisplayName);
                await CreateDynamicTableForTab(letterType.Id, letterType.DisplayName, fieldsToCreate);
            }
            else
            {
                _logger.LogInformation("ℹ️ [TAB-SERVICE] No dynamic fields to create");
            }

            _logger.LogInformation("🔄 [TAB-SERVICE] Mapping to DTO...");
            var result = await MapToDto(letterType);
            _logger.LogInformation("✅ [TAB-SERVICE] DTO mapping completed");
            _logger.LogInformation("🎉 [TAB-SERVICE] Letter type created successfully: {TypeKey}", letterType.TypeKey);
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [TAB-SERVICE] Error creating letter type: {TypeKey} - {Message}", 
                request.TypeKey, ex.Message);
            throw;
        }
    }

    public async Task<LetterTypeDefinitionDto> UpdateLetterTypeAsync(Guid id, UpdateLetterTypeRequest request, string userId)
    {
        try
        {
            var letterType = await _letterTypeRepository.GetByIdAsync(id);
            if (letterType == null)
            {
                throw new ArgumentException("Letter type not found");
            }

            // Update properties
            if (!string.IsNullOrEmpty(request.DisplayName))
                letterType.DisplayName = request.DisplayName;
            
            if (!string.IsNullOrEmpty(request.Description))
                letterType.Description = request.Description;
            
            if (!string.IsNullOrEmpty(request.DataSourceType))
                letterType.DataSourceType = request.DataSourceType;
            
            if (!string.IsNullOrEmpty(request.FieldConfiguration))
                letterType.FieldConfiguration = request.FieldConfiguration;
            
            if (!string.IsNullOrEmpty(request.TableSchema))
                letterType.TableSchema = request.TableSchema;

            if (request.IsActive.HasValue)
                letterType.IsActive = request.IsActive.Value;

            letterType.UpdatedAt = DateTime.UtcNow;

            await _letterTypeRepository.UpdateAsync(letterType);
            // Repository methods handle saving automatically

            _logger.LogInformation("Letter type updated successfully: {Id}", id);
            return await MapToDto(letterType);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating letter type: {Id}", id);
            throw;
        }
    }

    public async Task DeleteLetterTypeAsync(Guid id, string userId)
    {
        try
        {
            var letterType = await _letterTypeRepository.GetByIdAsync(id);
            if (letterType == null)
            {
                throw new ArgumentException("Letter type not found");
            }

            // Soft delete by setting IsActive to false
            letterType.IsActive = false;
            letterType.UpdatedAt = DateTime.UtcNow;

            await _letterTypeRepository.UpdateAsync(letterType);
            // Repository methods handle saving automatically

            _logger.LogInformation("Letter type deleted successfully: {Id}", id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting letter type: {Id}", id);
            throw;
        }
    }

    public async Task<bool> UpdateTabDepartmentAsync(Guid id, string department)
    {
        try
        {
            var letterType = await _letterTypeRepository.GetByIdAsync(id);
            if (letterType == null)
            {
                return false;
            }

            letterType.Department = department;
            letterType.UpdatedAt = DateTime.UtcNow;

            await _letterTypeRepository.UpdateAsync(letterType);
            // Repository methods handle saving automatically

            _logger.LogInformation("Tab department updated successfully: {Id} to {Department}", id, department);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating tab department: {Id}", id);
            throw;
        }
    }

    public async Task<IEnumerable<LetterTypeDefinitionDto>> GetLetterTypesAsync()
    {
        try
        {
            var letterTypes = await _letterTypeRepository.GetActiveAsync();
            var result = new List<LetterTypeDefinitionDto>();

            foreach (var letterType in letterTypes)
            {
                _logger.LogInformation("LetterType FieldConfiguration: {FieldConfiguration}", letterType.FieldConfiguration);
                result.Add(await MapToDto(letterType));
            }

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting letter types");
            throw;
        }
    }

    public async Task<LetterTypeDefinitionDto> GetLetterTypeAsync(Guid id)
    {
        try
        {
            var letterType = await _letterTypeRepository.GetByIdWithFieldsAsync(id);
            if (letterType == null || !letterType.IsActive)
            {
                throw new ArgumentException("Letter type not found");
            }

            return await MapToDto(letterType);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting letter type: {Id}", id);
            throw;
        }
    }

    public async Task<DynamicFieldDto> CreateFieldAsync(CreateDynamicFieldRequest request, string userId)
    {
        try
        {
            var field = new DynamicField
            {
                LetterTypeDefinitionId = request.LetterTypeDefinitionId,
                FieldKey = request.FieldKey,
                FieldName = request.FieldName,
                DisplayName = request.DisplayName,
                FieldType = request.FieldType,
                IsRequired = request.IsRequired,
                ValidationRules = request.ValidationRules,
                DefaultValue = request.DefaultValue,
                OrderIndex = request.OrderIndex
            };

            await _dynamicFieldRepository.AddAsync(field);
            // Repository methods handle saving automatically

            _logger.LogInformation("Dynamic field created successfully: {FieldKey}", field.FieldKey);
            return MapFieldToDto(field);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating dynamic field: {FieldKey}", request.FieldKey);
            throw;
        }
    }

    public async Task<DynamicFieldDto> UpdateFieldAsync(Guid id, UpdateDynamicFieldRequest request, string userId)
    {
        try
        {
            var field = await _dynamicFieldRepository.GetByIdAsync(id);
            if (field == null)
            {
                throw new ArgumentException("Dynamic field not found");
            }

            // Update properties
            if (!string.IsNullOrEmpty(request.FieldName))
                field.FieldName = request.FieldName;
            
            if (!string.IsNullOrEmpty(request.DisplayName))
                field.DisplayName = request.DisplayName;
            
            if (!string.IsNullOrEmpty(request.FieldType))
                field.FieldType = request.FieldType;
            
            if (request.IsRequired.HasValue)
                field.IsRequired = request.IsRequired.Value;
            
            if (!string.IsNullOrEmpty(request.ValidationRules))
                field.ValidationRules = request.ValidationRules;
            
            if (request.DefaultValue != null)
                field.DefaultValue = request.DefaultValue;
            
            if (request.OrderIndex.HasValue)
                field.OrderIndex = request.OrderIndex.Value;

            field.UpdatedAt = DateTime.UtcNow;

            await _dynamicFieldRepository.UpdateAsync(field);
            // Repository methods handle saving automatically

            _logger.LogInformation("Dynamic field updated successfully: {Id}", id);
            return MapFieldToDto(field);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating dynamic field: {Id}", id);
            throw;
        }
    }

    public async Task DeleteFieldAsync(Guid id, string userId)
    {
        try
        {
            var field = await _dynamicFieldRepository.GetByIdAsync(id);
            if (field == null)
            {
                throw new ArgumentException("Dynamic field not found");
            }

            await _dynamicFieldRepository.DeleteAsync(field);
            // Repository methods handle saving automatically

            _logger.LogInformation("Dynamic field deleted successfully: {Id}", id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting dynamic field: {Id}", id);
            throw;
        }
    }

    public async Task<IEnumerable<DynamicFieldDto>> GetFieldsAsync(Guid letterTypeId)
    {
        try
        {
            _logger.LogInformation("🔍 [FIELD-RETRIEVAL] Getting fields for letter type: {LetterTypeId}", letterTypeId);
            var fields = await _dynamicFieldRepository.GetByLetterTypeIdAsync(letterTypeId);
            _logger.LogInformation("🔍 [FIELD-RETRIEVAL] Found {FieldCount} fields for letter type: {LetterTypeId}", fields.Count(), letterTypeId);
            
            var result = fields
                .OrderBy(f => f.OrderIndex)
                .Select(MapFieldToDto)
                .ToList();
                
            _logger.LogInformation("🔍 [FIELD-RETRIEVAL] Mapped {FieldCount} field DTOs for letter type: {LetterTypeId}", result.Count, letterTypeId);
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting fields for letter type: {LetterTypeId}", letterTypeId);
            throw;
        }
    }


    private async Task<LetterTypeDefinitionDto> MapToDto(LetterTypeDefinition letterType)
    {
        _logger.LogInformation("🔍 [MAP-DTO] Mapping letter type to DTO: {LetterTypeId}", letterType.Id);
        
        // Use the already loaded DynamicFields if available, otherwise fetch them
        IEnumerable<DynamicFieldDto> fieldDtos;
        if (letterType.DynamicFields != null && letterType.DynamicFields.Any())
        {
            _logger.LogInformation("🔍 [MAP-DTO] Using pre-loaded DynamicFields: {FieldCount}", letterType.DynamicFields.Count);
            fieldDtos = letterType.DynamicFields
                .OrderBy(f => f.OrderIndex)
                .Select(MapFieldToDto)
                .ToList();
        }
        else
        {
            _logger.LogInformation("🔍 [MAP-DTO] DynamicFields not loaded, fetching from database");
            fieldDtos = await GetFieldsAsync(letterType.Id);
        }

        var dto = new LetterTypeDefinitionDto
        {
            Id = letterType.Id,
            TypeKey = letterType.TypeKey,
            DisplayName = letterType.DisplayName,
            Description = letterType.Description,
            DataSourceType = letterType.DataSourceType,
            FieldConfiguration = letterType.FieldConfiguration,
            TableSchema = letterType.TableSchema,
            IsActive = letterType.IsActive,
            Fields = fieldDtos.ToList(),
            CreatedAt = letterType.CreatedAt,
            UpdatedAt = letterType.UpdatedAt
        };

        _logger.LogInformation("🔍 [MAP-DTO] Mapped DTO FieldConfiguration: {FieldConfiguration}", dto.FieldConfiguration);
        _logger.LogInformation("🔍 [MAP-DTO] Mapped DTO Fields count: {FieldCount}", dto.Fields.Count);
        return dto;
    }

    private static DynamicFieldDto MapFieldToDto(DynamicField field)
    {
        return new DynamicFieldDto
        {
            Id = field.Id,
            LetterTypeDefinitionId = field.LetterTypeDefinitionId,
            FieldKey = field.FieldKey,
            FieldName = field.FieldName,
            DisplayName = field.DisplayName,
            FieldType = field.FieldType,
            IsRequired = field.IsRequired,
            ValidationRules = field.ValidationRules,
            DefaultValue = field.DefaultValue,
            OrderIndex = field.OrderIndex,
            CreatedAt = field.CreatedAt,
            UpdatedAt = field.UpdatedAt
        };
    }

    private async Task CreateDynamicTableForTab(Guid letterTypeId, string tabName, List<CreateDynamicFieldRequest> fields)
    {
        try
        {
            _logger.LogInformation("🏗️ [TAB-SERVICE] Creating dynamic table for tab: {TabName}", tabName);

            // Convert fields to ColumnDefinitions using FieldName (Excel headers) as column names
            var columns = fields.Select(field => new ColumnDefinition
            {
                ColumnName = field.FieldName, // Use FieldName directly as column name
                DataType = MapFieldTypeToSqlType(field.FieldType),
                MaxLength = GetMaxLengthForFieldType(field.FieldType),
                IsNullable = !field.IsRequired,
                IsPrimaryKey = false,
                DefaultValue = field.DefaultValue
            }).ToList();

            // Create the dynamic table (without data initially)
            var tableName = await _dynamicTableService.CreateDynamicTableAsync(letterTypeId, Guid.Empty, columns, new List<Dictionary<string, object>>());

            _logger.LogInformation("✅ [TAB-SERVICE] Dynamic table created successfully: {TableName}", tableName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [TAB-SERVICE] Error creating dynamic table for tab: {TabName}", tabName);
            throw;
        }
    }

    private static string MapFieldTypeToSqlType(string fieldType)
    {
        // All columns are string type for simplicity
        return "string";
    }

    private static int GetMaxLengthForFieldType(string fieldType)
    {
        // All columns are string type with max length 255
        return 255;
    }

    private static string SanitizeColumnName(string columnName)
    {
        // Remove special characters and replace spaces with underscores
        var sanitized = System.Text.RegularExpressions.Regex.Replace(columnName, @"[^a-zA-Z0-9_]", "_");
        
        // Ensure it starts with a letter or underscore
        if (char.IsDigit(sanitized[0]))
            sanitized = "_" + sanitized;

        return sanitized;
    }
}

// DTOs for parsing field configuration JSON
public class FieldConfigurationDto
{
    [JsonPropertyName("fields")]
    public List<FieldConfigurationFieldDto> Fields { get; set; } = new List<FieldConfigurationFieldDto>();
}

public class FieldConfigurationFieldDto
{
    [JsonPropertyName("fieldKey")]
    public string FieldKey { get; set; } = string.Empty;
    
    [JsonPropertyName("fieldName")]
    public string FieldName { get; set; } = string.Empty;
    
    [JsonPropertyName("displayName")]
    public string DisplayName { get; set; } = string.Empty;
    
    [JsonPropertyName("fieldType")]
    public string FieldType { get; set; } = string.Empty;
    
    [JsonPropertyName("isRequired")]
    public bool IsRequired { get; set; }
    
    [JsonPropertyName("order")]
    public int Order { get; set; }
}