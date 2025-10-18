using System.IO.Compression;
using Microsoft.AspNetCore.Hosting;
using DocHub.Core.Entities;
using DocHub.Core.Interfaces;
using DocHub.Core.Interfaces.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Syncfusion.DocIO.DLS;
using Syncfusion.DocIORenderer;
using Syncfusion.Pdf;
using Syncfusion.DocIO;
using System.Text.RegularExpressions;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using DocHub.Shared.DTOs.Tabs;
using System.Data.SqlClient;
using DocHub.Shared.DTOs.Common;
using System.Data.Common;
using DocHub.Infrastructure.Data;
using DocumentFormat.OpenXml.Packaging;
using System.Globalization;
using DocumentFormat.OpenXml.Wordprocessing;
using DocumentFormat.OpenXml.Drawing;
using DocumentFormat.OpenXml.Drawing.Pictures;
using SystemPath = System.IO.Path;

namespace DocHub.Application.Services;

public class DynamicLetterGenerationService : IDynamicLetterGenerationService
{
    private readonly IDynamicFieldRepository _dynamicFieldRepository;
    private readonly IFileReferenceRepository _fileReferenceRepository;
    private readonly ISignatureCleanupService _signatureCleanupService;
    private readonly ILogger<DynamicLetterGenerationService> _logger;
    private readonly IRepository<TableSchema> _tableSchemaRepository;
    private readonly IConfiguration _configuration;
    private readonly IGeneratedDocumentRepository _generatedDocumentRepository;
    private readonly IUserRepository _userRepository;

    public DynamicLetterGenerationService(
        IDynamicFieldRepository dynamicFieldRepository,
        IFileReferenceRepository fileReferenceRepository,
        ISignatureCleanupService signatureCleanupService,
        ILogger<DynamicLetterGenerationService> logger,
        IRepository<TableSchema> tableSchemaRepository,
        IConfiguration configuration,
        IGeneratedDocumentRepository generatedDocumentRepository,
        IUserRepository userRepository)
    {
        _dynamicFieldRepository = dynamicFieldRepository;
        _fileReferenceRepository = fileReferenceRepository;
        _signatureCleanupService = signatureCleanupService;
        _logger = logger;
        _tableSchemaRepository = tableSchemaRepository;
        _configuration = configuration;
        _generatedDocumentRepository = generatedDocumentRepository;
        _userRepository = userRepository;
    }

    public async Task<byte[]> GenerateLetterAsync(DynamicTabDto tab, EmployeeDto employee, DocumentTemplate template, string? signaturePath = null, Dictionary<string, object>? employeeData = null, bool storeInDatabase = true)
    {
        try
        {
            _logger.LogInformation("Starting letter generation for tab: {TabId}, employee: {EmployeeId}", tab.Id, employee.Id);

            // Get the dynamic fields for this tab from the tab configuration
            var dynamicFields = GetDynamicFieldsFromTab(tab);
            
            // Get employee data from dynamic table or use provided data
            Dictionary<string, object> employeeDataDict;
            if (employeeData != null && employeeData.Any())
            {
                _logger.LogInformation("Using provided employee data for employee: {EmployeeId} with {Count} fields", employee.EmployeeId, employeeData.Count);
                employeeDataDict = employeeData;
            }
            else
            {
                _logger.LogInformation("No provided employee data, fetching from dynamic table for employee: {EmployeeId}", employee.EmployeeId);
                employeeDataDict = await GetEmployeeDataFromDynamicTable(employee.EmployeeId, tab);
            }
            
            // Create placeholder mapping
            var placeholderMap = CreatePlaceholderMapping(employee, employeeDataDict, dynamicFields);

            _logger.LogInformation("Generated placeholder map with {Count} entries", placeholderMap.Count);

            // Read template file
            var templateBytes = await ReadTemplateFile(template);
            
            // Process the template
            var letterBytes = await ProcessTemplate(templateBytes, placeholderMap, signaturePath);

            // Store the generated letter in the database (skip for previews)
            if (storeInDatabase)
            {
                var signatureId = await GetSignatureIdFromPath(signaturePath);
                await StoreGeneratedLetter(tab, employee, template, signatureId, letterBytes, employeeDataDict);
                _logger.LogInformation("Letter generated and stored successfully for employee: {EmployeeId}", employee.Id);
            }
            else
            {
                _logger.LogInformation("Letter generated (preview mode - not stored) for employee: {EmployeeId}", employee.Id);
            }

            return letterBytes;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating letter for tab: {TabId}, employee: {EmployeeId}", tab.Id, employee.Id);
            throw;
        }
    }

    public async Task<byte[]> GenerateLetterZipAsync(DynamicTabDto tab, List<(EmployeeDto employee, DocumentTemplate template)> employees, string? signaturePath = null)
    {
        try
        {
            _logger.LogInformation("🔍 [ZIP-GENERATION] Starting ZIP generation for {Count} employees in tab: {TabId}", employees.Count, tab.Id);
            
            using var zipStream = new MemoryStream();
            using (var archive = new ZipArchive(zipStream, ZipArchiveMode.Create, true))
            {
                var successCount = 0;
                var failureCount = 0;
                
                foreach (var (employee, template) in employees)
                {
                    try
                    {
                        _logger.LogInformation("🔍 [ZIP-GENERATION] Generating letter for employee: {EmployeeId}", employee.EmployeeId);
                        
                        // Get employee dynamic data for placeholder replacement
                        var employeeData = employee.DynamicFields ?? new Dictionary<string, object>();
                        
                        _logger.LogInformation("🔍 [ZIP-GENERATION] Employee.DynamicFields has {Count} entries", employeeData.Count);
                        if (employeeData.Any())
                        {
                            _logger.LogInformation("🔍 [ZIP-GENERATION] Employee.DynamicFields keys: {Keys}", string.Join(", ", employeeData.Keys));
                            _logger.LogInformation("🔍 [ZIP-GENERATION] Employee.DynamicFields full data: {Data}", 
                                System.Text.Json.JsonSerializer.Serialize(employeeData, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
                        }
                        else
                        {
                            _logger.LogWarning("⚠️ [ZIP-GENERATION] Employee.DynamicFields is EMPTY! Will fetch from database instead.");
                        }
                        
                        // Generate letter WITH database storage (storeInDatabase = true)
                        var letterBytes = await GenerateLetterAsync(tab, employee, template, signaturePath, employeeData, storeInDatabase: true);
                        var fileName = $"{employee.EmployeeId}_{tab.Name.Replace(" ", "_")}.docx";
                        var entry = archive.CreateEntry(fileName);

                        using var entryStream = entry.Open();
                        entryStream.Write(letterBytes, 0, letterBytes.Length);
                        
                        successCount++;
                        _logger.LogInformation("✅ [ZIP-GENERATION] Successfully generated letter for employee: {EmployeeId}", employee.EmployeeId);
                    }
                    catch (Exception ex)
                    {
                        failureCount++;
                        _logger.LogError(ex, "❌ [ZIP-GENERATION] Error generating letter for employee: {EmployeeId}", employee.Id);
                        // Continue with other employees
                    }
                }
                
                _logger.LogInformation("✅ [ZIP-GENERATION] Completed: {SuccessCount} successful, {FailureCount} failed", successCount, failureCount);
            }

            zipStream.Position = 0;
            var zipBytes = zipStream.ToArray();
            _logger.LogInformation("✅ [ZIP-GENERATION] ZIP file created successfully: {Size} bytes for {Count} employees", zipBytes.Length, employees.Count);
            return zipBytes;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [ZIP-GENERATION] Error generating letter ZIP for tab: {TabId}", tab.Id);
            throw;
        }
    }

    public async Task<byte[]?> GeneratePdfPreviewAsync(DynamicTabDto tab, EmployeeDto employee, DocumentTemplate template, string? signaturePath = null, Dictionary<string, object>? employeeData = null)
    {
        try
        {
            _logger.LogInformation("Generating PDF preview for employee: {EmployeeId} (preview mode - will not be stored)", employee.Id);
            
            // Generate new PDF without storing in database (storeInDatabase = false)
            var docxBytes = await GenerateLetterAsync(tab, employee, template, signaturePath, employeeData, storeInDatabase: false);
            var pdfBytes = ConvertDocxToPdf(docxBytes);

            _logger.LogInformation("PDF preview generated successfully for employee: {EmployeeId}", employee.Id);
            return pdfBytes;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to generate PDF preview for employee: {EmployeeId}", employee.Id);
            return null;
        }
    }


    public byte[] ConvertDocxToPdf(byte[] docxBytes)
    {
        try
        {
            using var stream = new MemoryStream(docxBytes);
            var wordDocument = new WordDocument(stream, Syncfusion.DocIO.FormatType.Docx);

            using var renderer = new DocIORenderer();
            using var pdfDocument = renderer.ConvertToPDF(wordDocument);
            using var pdfStream = new MemoryStream();

            pdfDocument.Save(pdfStream);
            pdfDocument.Close();

            _logger.LogInformation("DOCX to PDF conversion successful");
            return pdfStream.ToArray();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during DOCX to PDF conversion");
            throw;
        }
    }

    private List<DynamicField> GetDynamicFieldsFromTab(DynamicTabDto tab)
    {
        var fields = new List<DynamicField>();
        
        if (tab.Fields != null)
        {
            foreach (var fieldConfig in tab.Fields)
            {
                fields.Add(new DynamicField
                {
                    Id = Guid.NewGuid(), // Generate a temporary ID
                    FieldKey = fieldConfig.Name,
                    FieldName = fieldConfig.Name,
                    DisplayName = fieldConfig.DisplayName,
                    FieldType = fieldConfig.Type,
                    IsRequired = fieldConfig.Required,
                    OrderIndex = fieldConfig.Order,
                    LetterTypeDefinitionId = Guid.Parse(tab.Id),
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                });
            }
        }
        
        return fields;
    }

    private async Task<List<DynamicField>> GetDynamicFieldsForTab(string tabId)
    {
        var allFields = await _dynamicFieldRepository.GetAllAsync();
        var fields = allFields
            .Where(f => f.LetterTypeDefinitionId == Guid.Parse(tabId))
            .ToList();
        return fields;
    }

    private async Task<Dictionary<string, object>> GetEmployeeDataFromDynamicTable(string employeeId, DynamicTabDto tab)
    {
        try
        {
            var employeeData = new Dictionary<string, object>();
            
            // Get the table schema for this tab
            var tableSchema = await _tableSchemaRepository.FirstOrDefaultAsync(ts => ts.LetterTypeDefinitionId == Guid.Parse(tab.Id));
            if (tableSchema == null)
            {
                _logger.LogWarning("No table schema found for tab: {TabId}", tab.Id);
                return employeeData;
            }

            // Query the dynamic table to get employee data
            var tableName = tableSchema.TableName;
            var query = $"SELECT * FROM [{tableName}] WHERE [EMP ID] = @EmployeeId";
            
            var connectionString = _configuration.GetConnectionString("DefaultConnection");
            using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();
            using var command = connection.CreateCommand();
            command.CommandText = query;
            var parameter = command.CreateParameter();
            parameter.ParameterName = "@EmployeeId";
            parameter.Value = employeeId;
            command.Parameters.Add(parameter);

            using var reader = await command.ExecuteReaderAsync();
            
            if (await reader.ReadAsync())
            {
                for (int i = 0; i < reader.FieldCount; i++)
                {
                    var columnName = reader.GetName(i);
                    var value = reader.IsDBNull(i) ? null : reader.GetValue(i);
                    employeeData[columnName] = value ?? string.Empty;
                }
                
                _logger.LogInformation("Retrieved employee data from dynamic table for {EmployeeId}: {Count} fields", employeeId, employeeData.Count);
                _logger.LogInformation("Employee data keys: {Keys}", string.Join(", ", employeeData.Keys));
            }
            else
            {
                _logger.LogWarning("Employee {EmployeeId} not found in dynamic table {TableName}", employeeId, tableName);
            }

            return employeeData;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving employee data from dynamic table for employee: {EmployeeId}", employeeId);
            return new Dictionary<string, object>();
        }
    }

    private Dictionary<string, string> CreatePlaceholderMapping(EmployeeDto employee, Dictionary<string, object> employeeData, List<DynamicField> fields)
    {
        var placeholderMap = new Dictionary<string, string>();

        _logger.LogInformation("🔍 [PLACEHOLDER-MAPPING] Creating placeholder mapping for employee: {EmployeeId}", employee.EmployeeId);
        _logger.LogInformation("🔍 [PLACEHOLDER-MAPPING] Employee data: {EmployeeData}", System.Text.Json.JsonSerializer.Serialize(employee, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        _logger.LogInformation("🔍 [PLACEHOLDER-MAPPING] Available employee data keys: {Keys}", string.Join(", ", employeeData.Keys));
        _logger.LogInformation("🔍 [PLACEHOLDER-MAPPING] Employee data values: {Values}", System.Text.Json.JsonSerializer.Serialize(employeeData, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        _logger.LogInformation("🔍 [PLACEHOLDER-MAPPING] Available field configurations: {Fields}", string.Join(", ", fields.Select(f => f.FieldKey)));

        // Map standard employee fields with template-expected names
        placeholderMap["EmpName"] = employee.Name ?? string.Empty;
        placeholderMap["EmpID"] = employee.EmployeeId ?? string.Empty;
        placeholderMap["Email"] = employee.Email ?? string.Empty;
        placeholderMap["FirstName"] = employee.FirstName ?? string.Empty;
        placeholderMap["LastName"] = employee.LastName ?? string.Empty;
        
        // Map common template placeholders that might be used
        // These will be overridden by dynamic field mapping below if data is available
        placeholderMap["DOJ"] = employee.HireDate?.ToString("dd-MMM-yyyy") ?? string.Empty;
        placeholderMap["LWD"] = string.Empty; // Will be filled from dynamic data
        placeholderMap["CTC"] = string.Empty; // Will be filled from dynamic data
        placeholderMap["DateOfJoining"] = employee.HireDate?.ToString("dd-MMM-yyyy") ?? string.Empty;
        placeholderMap["LastWorkingDay"] = string.Empty; // Will be filled from dynamic data
        placeholderMap["Salary"] = string.Empty; // Will be filled from dynamic data

        // Map dynamic fields from the tab configuration
        foreach (var field in fields)
        {
            var fieldKey = field.FieldKey ?? string.Empty;
            
            // Try multiple naming variations to find the data
            var possibleKeys = new[]
            {
                field.DisplayName?.Trim(),        // Frontend uses DisplayName as key
                field.FieldName?.Trim(),         // Database might use FieldName
                field.FieldKey?.Trim(),          // Or FieldKey
                field.DisplayName?.Replace(" ", "").Replace(".", "").Replace("_", ""), // Normalized DisplayName
                field.FieldKey?.Replace("_", " ").Replace(".", " ")  // FieldKey with spaces
            }.Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList();

            bool found = false;
            object? matchedValue = null;
            string? matchedKey = null;
            
            foreach (var possibleKey in possibleKeys)
            {
                if (employeeData.TryGetValue(possibleKey!, out var value))
                {
                    matchedValue = value;
                    matchedKey = possibleKey;
                    found = true;
                    break;
                }
                
                // Also try case-insensitive match
                var caseInsensitiveMatch = employeeData.FirstOrDefault(kvp => 
                    string.Equals(kvp.Key, possibleKey, StringComparison.OrdinalIgnoreCase));
                if (caseInsensitiveMatch.Key != null)
                {
                    matchedValue = caseInsensitiveMatch.Value;
                    matchedKey = caseInsensitiveMatch.Key;
                    found = true;
                    break;
                }
            }
            
            if (found && matchedValue != null)
            {
                var formatted = FormatIfDateLike(fieldKey, matchedValue);
                placeholderMap[fieldKey] = formatted;
                _logger.LogInformation("✅ Mapped field {FieldKey} from key '{MatchedKey}' to value: '{Value}'", fieldKey, matchedKey, matchedValue);
            }
            else
            {
                _logger.LogWarning("❌ No data found for field {FieldKey} (tried: {PossibleKeys})", fieldKey, string.Join(", ", possibleKeys));
            }
        }

        // Map common field variations with template-expected names
        var commonMappings = new Dictionary<string, string[]>
        {
            ["EmpID"] = new[] { "Emp. Code", "EMP ID", "EmployeeId", "Employee_ID", "empid", "emp._code" },
            ["EmpName"] = new[] { "Emp. Name", "EMP NAME", "EmployeeName", "Employee_Name", "Name", "empname", "emp._name" },
            ["Client"] = new[] { "Client", "CLIENT", "Company", "client" },
            ["DOJ"] = new[] { "DOJ", "DateOfJoining", "JoinDate", "doj" },
            ["LWD"] = new[] { "LWD", "LastWorkingDay", "Last Working Day", "EndDate", "lwd" },
            ["Designation"] = new[] { "Designation", "DESIGNATION", "Position", "Role", "designation" },
            ["CTC"] = new[] { "CTC", "Salary", "Compensation", "ctc" },
            ["Email"] = new[] { "Email", "EMAIL", "EmailAddress", "email" }
        };

        foreach (var mapping in commonMappings)
        {
            if (!placeholderMap.ContainsKey(mapping.Key) || string.IsNullOrEmpty(placeholderMap[mapping.Key]))
            {
                foreach (var fieldName in mapping.Value)
                {
                    if (employeeData.TryGetValue(fieldName, out var value))
                    {
                        var stringValue = FormatIfDateLike(mapping.Key, value);
                        if (!string.IsNullOrEmpty(stringValue))
                        {
                            placeholderMap[mapping.Key] = stringValue;
                            _logger.LogInformation("✅ Mapped common field {MappingKey} from '{FieldName}' to value: '{Value}'", mapping.Key, fieldName, stringValue);
                            break;
                        }
                    }
                }
            }
        }

        // ✅ CRITICAL: Add ALL employee data with EXACT field names (e.g., "Emp. Name", "Emp. Code")
        // This ensures content controls tagged with exact field names will find their match
        foreach (var kvp in employeeData)
        {
            var key = kvp.Key;
            var value = FormatIfDateLike(key, kvp.Value);
            
            // Add with exact key from data (don't override if already exists)
            if (!string.IsNullOrEmpty(key) && !placeholderMap.ContainsKey(key))
            {
                placeholderMap[key] = value;
                _logger.LogInformation("✅ Added exact field name '{Key}' = '{Value}' to placeholder map", key, value);
            }
        }

        // If we still don't have values for key fields, try to provide default values
        if (!placeholderMap.ContainsKey("DOJ") || string.IsNullOrEmpty(placeholderMap["DOJ"]))
        {
            placeholderMap["DOJ"] = "N/A";
            _logger.LogInformation("Set default value for DOJ: N/A");
        }
        if (!placeholderMap.ContainsKey("LWD") || string.IsNullOrEmpty(placeholderMap["LWD"]))
        {
            placeholderMap["LWD"] = "N/A";
            _logger.LogInformation("Set default value for LWD: N/A");
        }
        if (!placeholderMap.ContainsKey("Designation") || string.IsNullOrEmpty(placeholderMap["Designation"]))
        {
            placeholderMap["Designation"] = "N/A";
            _logger.LogInformation("Set default value for Designation: N/A");
        }
        if (!placeholderMap.ContainsKey("CTC") || string.IsNullOrEmpty(placeholderMap["CTC"]))
        {
            placeholderMap["CTC"] = "N/A";
            _logger.LogInformation("Set default value for CTC: N/A");
        }

        // Add common placeholders
        placeholderMap["Date"] = DateTime.Now.ToString("dd-MMM-yyyy");
        placeholderMap["CurrentDate"] = DateTime.Now.ToString("dd-MMM-yyyy");
        placeholderMap["CurrentTime"] = DateTime.Now.ToString("HH:mm:ss");
        placeholderMap["CompanyName"] = "Collabera Talent Solutions Pvt. Ltd";

        _logger.LogInformation("🔍 [PLACEHOLDER-MAPPING] Created placeholder mapping with {Count} entries: {Mappings}", 
            placeholderMap.Count, 
            string.Join(", ", placeholderMap.Select(kvp => $"{kvp.Key}={kvp.Value}")));
        
        _logger.LogInformation("🔍 [PLACEHOLDER-MAPPING] Final placeholder map: {PlaceholderMap}", 
            System.Text.Json.JsonSerializer.Serialize(placeholderMap, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        
        return placeholderMap;
    }

    private static string FormatIfDateLike(string? fieldKey, object? value)
    {
        try
        {
            if (value == null) return string.Empty;
            if (value is DateTime dt)
            {
                return dt.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture);
            }
            var s = value.ToString() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(s)) return string.Empty;

            // Quick hints by field name
            var key = fieldKey?.ToLowerInvariant() ?? string.Empty;
            var looksLikeDateField = key.Contains("date") || key.Contains("doj") || key.Contains("lwd") || key.Contains("joining") || key.Contains("appointment");

            // Try exact formats first
            string[] formats = new[]
            {
                "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "d-M-yyyy", "dd.MM.yyyy",
                "yyyy-MM-dd", "M/d/yyyy", "MM/dd/yyyy", "dd-MMM-yyyy", "d-MMM-yyyy"
            };
            if (DateTime.TryParseExact(s.Trim(), formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            {
                return parsed.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture);
            }
            // Fallback relaxed parse when the field name suggests a date
            if (looksLikeDateField && DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
            {
                return parsed.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture);
            }
            return s;
        }
        catch
        {
            return value?.ToString() ?? string.Empty;
        }
    }

    private async Task<byte[]> ReadTemplateFile(DocumentTemplate template)
    {
        try
        {
            // If File navigation property is not loaded, load it from database
            if (template.File == null)
            {
                _logger.LogInformation("🔍 [READ-TEMPLATE] File property not loaded, fetching from database for FileId: {FileId}", template.FileId);
                var fileReference = await _fileReferenceRepository.GetByIdAsync(template.FileId);
                if (fileReference != null)
                {
                    template.File = fileReference;
                    _logger.LogInformation("✅ [READ-TEMPLATE] Loaded file reference: {FilePath}", fileReference.FilePath);
                }
                else
                {
                    _logger.LogError("❌ [READ-TEMPLATE] FileReference not found in database for FileId: {FileId}", template.FileId);
                }
            }
            
            // Try to read from the file path if it's available
            if (template.File != null && !string.IsNullOrEmpty(template.File.FilePath) && File.Exists(template.File.FilePath))
            {
                _logger.LogInformation("✅ [READ-TEMPLATE] Reading template from File.FilePath: {FilePath}", template.File.FilePath);
                return await File.ReadAllBytesAsync(template.File.FilePath);
            }

            // If the file reference is not loaded, try to construct the path
            var uploadsPath = SystemPath.Combine(Directory.GetCurrentDirectory(), "uploads", "template");
            _logger.LogWarning("⚠️ [READ-TEMPLATE] File path not found or doesn't exist. Looking for template file in: {UploadsPath}", uploadsPath);
            
            // Try different file naming patterns
            var possibleFileNames = new[]
            {
                $"{template.FileId}.docx",
                $"{template.FileId}.doc",
                template.File?.FileName ?? $"{template.Name}.docx",
                template.File?.FileName ?? $"{template.Name}.doc"
            };

            foreach (var fileName in possibleFileNames)
            {
                var filePath = SystemPath.Combine(uploadsPath, fileName);
                _logger.LogInformation("Checking file path: {FilePath}", filePath);
                
                if (File.Exists(filePath))
                {
                    _logger.LogInformation("Found template file at: {FilePath}", filePath);
                    return await File.ReadAllBytesAsync(filePath);
                }
            }

            // If no specific file found, try to find any .docx file in the template directory
            var templateFiles = Directory.GetFiles(uploadsPath, "*.docx");
            if (templateFiles.Length > 0)
            {
                _logger.LogInformation("No specific template found, using first available template: {FilePath}", templateFiles[0]);
                return await File.ReadAllBytesAsync(templateFiles[0]);
            }

            throw new FileNotFoundException($"Template file not found for template: {template.Id}. Checked paths: {string.Join(", ", possibleFileNames.Select(f => SystemPath.Combine(uploadsPath, f)))}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error reading template file: {TemplateId}", template.Id);
            throw;
        }
    }

    private async Task<byte[]> ProcessTemplate(byte[] templateBytes, Dictionary<string, string> placeholderMap, string? signaturePath = null)
    {
        try
        {
            using var templateStream = new MemoryStream(templateBytes);
            using var wordDoc = new WordDocument(templateStream, FormatType.Docx);
            using var outputStream = new MemoryStream();

            _logger.LogInformation("Processing Word document with Syncfusion DocIO - filling Rich Content Controls ONLY");

            // Fill Rich Content Controls ONLY - do NOT replace plain text
            FillRichContentControls(wordDoc, placeholderMap);
            
            // Plain text replacement DISABLED - only content controls will be filled
            _logger.LogInformation("=== CONTENT CONTROL FILLING COMPLETE (plain text replacement disabled) ===");

            // Handle signature replacement separately
            if (!string.IsNullOrEmpty(signaturePath))
            {
                // Convert to OpenXML for signature processing
                using var docxStream = new MemoryStream();
                wordDoc.Save(docxStream, Syncfusion.DocIO.FormatType.Docx);
                docxStream.Position = 0;

                 // Process signature using OpenXML (also fills SdtCell/SdtBlock content controls that Syncfusion can't handle)
                 await ProcessSignaturePlaceholderAsync(docxStream, signaturePath, placeholderMap);

                // Create new WordDocument from the updated stream
                docxStream.Position = 0;
                using var updatedWordDoc = new WordDocument(docxStream, Syncfusion.DocIO.FormatType.Docx);
                
                // Save the final document
                updatedWordDoc.Save(outputStream, FormatType.Docx);
            }
            else
            {
                // Save the document without signature processing
                wordDoc.Save(outputStream, FormatType.Docx);
            }

            return outputStream.ToArray();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing template with Syncfusion");
            throw;
        }
    }

    private void ReplaceTextPlaceholders(WordDocument wordDoc, Dictionary<string, string> placeholderMap)
    {
        try
        {
            int totalReplacements = 0;
            
            foreach (var placeholder in placeholderMap)
            {
                // Try different placeholder formats
                var placeholderVariations = new[]
                {
                    placeholder.Key,                    // Plain text: Emp. Name
                    $"{{{placeholder.Key}}}",           // Braces: {Emp. Name}
                    $"<<{placeholder.Key}>>",           // Angle brackets: <<Emp. Name>>
                    $"[{placeholder.Key}]",             // Square brackets: [Emp. Name]
                };
                
                foreach (var variation in placeholderVariations)
                {
                    // Use FindAll with ReplaceAll to replace ALL occurrences
                    var textSelection = wordDoc.Find(variation, false, false);
                    if (textSelection != null)
                    {
                        // Replace all occurrences using a loop
                        int count = 0;
                        while (textSelection != null)
                        {
                            textSelection.GetAsOneRange().Text = placeholder.Value;
                            count++;
                            textSelection = wordDoc.Find(variation, false, false);
                        }
                        
                        if (count > 0)
                        {
                            totalReplacements += count;
                            _logger.LogInformation("✅ Replaced {Count} occurrence(s) of '{Placeholder}' with '{Value}'", 
                                count, variation, placeholder.Value);
                        }
                    }
                }
            }
            
            _logger.LogInformation("Total text replacements made: {TotalReplacements}", totalReplacements);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in plain text placeholder replacement");
            // Don't throw - continue processing even if text replacement fails
        }
    }

    private void FillRichContentControls(WordDocument wordDoc, Dictionary<string, string> placeholderMap)
    {
        try
        {
            _logger.LogInformation("=== STARTING RICH TEXT CONTENT CONTROL PROCESSING ===");
            _logger.LogInformation("Available placeholder data: {Placeholders}", string.Join(", ", placeholderMap.Keys));
            _logger.LogInformation("🔍 [TEMPLATE-DEBUG] Placeholder map keys: {Keys}", string.Join(", ", placeholderMap.Keys));
            _logger.LogInformation("🔍 [TEMPLATE-DEBUG] Placeholder map values: {Values}", string.Join(", ", placeholderMap.Values));

            int totalContentControls = 0;
            int filledControls = 0;

            // Process all sections
            foreach (IWSection section in wordDoc.Sections)
            {
                _logger.LogInformation("Processing section {SectionIndex}", wordDoc.Sections.IndexOf(section));
                
                // Process body paragraphs
                foreach (IWParagraph paragraph in section.Paragraphs)
                {
                    ProcessParagraphForContentControls(paragraph, placeholderMap, ref totalContentControls, ref filledControls);
                }
                
                // Process tables in body
                foreach (WTable table in section.Tables)
                {
                    ProcessTableForContentControls(table, placeholderMap, ref totalContentControls, ref filledControls);
                }
                
                // Process text boxes in body
                foreach (var entity in section.Body.ChildEntities)
                {
                    if (entity is WTextBox textBox)
                    {
                        _logger.LogInformation("🔍 [SECTION] Found text box in section body, processing content");
                        ProcessTextBoxForContentControls(textBox, placeholderMap, ref totalContentControls, ref filledControls);
                    }
                }
            }

            _logger.LogInformation("=== RICH TEXT CONTENT CONTROL PROCESSING COMPLETE ===");
            _logger.LogInformation("Total content controls found: {TotalCount}", totalContentControls);
            _logger.LogInformation("Successfully filled: {FilledCount}", filledControls);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error filling Rich Content Controls");
            throw;
        }
    }

    private void ProcessParagraphForContentControls(IWParagraph paragraph, Dictionary<string, string> placeholderMap, ref int totalContentControls, ref int filledControls)
    {
        try
        {
            foreach (ParagraphItem item in paragraph.ChildEntities)
            {
                        if (item is InlineContentControl inlineControl)
                        {
                            totalContentControls++;
                            var tagName = inlineControl.ContentControlProperties?.Tag ?? string.Empty;
                    _logger.LogInformation("🔍 [CONTENT-CONTROL] Found InlineContentControl with tag: '{TagName}'", tagName);
                    
                    if (tagName.Trim() != "Signature") // Skip signature content controls
                            {
                                ProcessInlineContentControl(inlineControl, placeholderMap, ref filledControls);
                            }
                            else
                            {
                        _logger.LogInformation("Skipping Signature content control - will be handled separately");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing paragraph for content controls");
        }
    }


    private void ProcessInlineContentControl(InlineContentControl inlineControl, Dictionary<string, string> placeholderMap, ref int filledControls)
    {
        try
        {
            var tagName = inlineControl.ContentControlProperties?.Tag ?? string.Empty;
            var title = inlineControl.ContentControlProperties?.Title ?? string.Empty;
            
            _logger.LogInformation("🔍 [TEMPLATE-DEBUG] Processing InlineContentControl - Tag: '{TagName}', Title: '{Title}'", tagName, title);

            // Try to find matching data
                                string? valueToFill = null;
            string matchedKey = string.Empty;
                                
                                // Try exact match first
                                if (placeholderMap.TryGetValue(tagName, out valueToFill))
                                {
                matchedKey = tagName;
                                    _logger.LogInformation("🔍 [TEMPLATE-DEBUG] Found exact match for tag {TagName}: {Value}", tagName, valueToFill);
                                }
                                else
                                {
                                    _logger.LogInformation("🔍 [TEMPLATE-DEBUG] No exact match for tag '{TagName}'. Available keys: {Keys}", tagName, string.Join(", ", placeholderMap.Keys));
                                    
                                    // Try case-insensitive match
                                    var caseInsensitiveMatch = placeholderMap.FirstOrDefault(kvp => 
                                        string.Equals(kvp.Key, tagName, StringComparison.OrdinalIgnoreCase));
                                    
                                    if (!string.IsNullOrEmpty(caseInsensitiveMatch.Key))
                                    {
                                        valueToFill = caseInsensitiveMatch.Value;
                    matchedKey = caseInsensitiveMatch.Key;
                                        _logger.LogInformation("🔍 [TEMPLATE-DEBUG] Found case-insensitive match for tag {TagName}: {Value}", tagName, valueToFill);
                                    }
                                    else
                                    {
                                        _logger.LogWarning("🔍 [TEMPLATE-DEBUG] No match found for tag '{TagName}' in placeholder map", tagName);
                                    }
                                }

                                if (!string.IsNullOrEmpty(valueToFill))
                                {
                                    // Clear existing content and add new text
                                    inlineControl.ParagraphItems.Clear();
                var textRange = new WTextRange(inlineControl.Document);
                                    textRange.Text = valueToFill;
                                    inlineControl.ParagraphItems.Add(textRange);
                                    
                _logger.LogInformation("Successfully filled InlineContentControl {TagName} with value: {Value}", tagName, valueToFill);
                filledControls++;
                                }
                                else
                                {
                _logger.LogWarning("No matching data found for InlineContentControl tag: '{TagName}'. Available keys: {AvailableKeys}", 
                                        tagName, string.Join(", ", placeholderMap.Keys));
                                }
                            }
                            catch (Exception ex)
                            {
            _logger.LogError(ex, "Error processing InlineContentControl with tag: {TagName}", inlineControl.ContentControlProperties?.Tag);
        }
    }

    private void ProcessTableForContentControls(WTable table, Dictionary<string, string> placeholderMap, ref int totalContentControls, ref int filledControls)
    {
        try
        {
            _logger.LogInformation("🔍 [TABLE] Processing table with {RowCount} rows", table.Rows.Count);
            
            foreach (WTableRow row in table.Rows)
            {
                _logger.LogInformation("🔍 [TABLE] Processing row with {CellCount} cells", row.Cells.Count);
                foreach (WTableCell cell in row.Cells)
                {
                    _logger.LogInformation("🔍 [TABLE] Processing cell with {ParagraphCount} paragraphs", cell.Paragraphs.Count);
                    
                    // Process paragraphs in this cell
                    foreach (IWParagraph paragraph in cell.Paragraphs)
                    {
                        ProcessParagraphForContentControls(paragraph, placeholderMap, ref totalContentControls, ref filledControls);
                    }
                    
                    // Process nested tables in this cell
                    foreach (WTable nestedTable in cell.Tables)
                    {
                        _logger.LogInformation("🔍 [TABLE] Found nested table, processing recursively");
                        ProcessTableForContentControls(nestedTable, placeholderMap, ref totalContentControls, ref filledControls);
                    }
                    
                    // Process text boxes in this cell
                    foreach (var entity in cell.ChildEntities)
                    {
                        if (entity is WTextBox textBox)
                        {
                            _logger.LogInformation("🔍 [TABLE] Found text box in cell, processing content");
                            ProcessTextBoxForContentControls(textBox, placeholderMap, ref totalContentControls, ref filledControls);
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing table for content controls");
        }
    }

    private void ProcessTextBoxForContentControls(WTextBox textBox, Dictionary<string, string> placeholderMap, ref int totalContentControls, ref int filledControls)
    {
        try
        {
            _logger.LogInformation("🔍 [TEXTBOX] Processing text box");
            foreach (var entity in textBox.ChildEntities)
            {
                if (entity is IWParagraph paragraph)
                {
                    ProcessParagraphForContentControls(paragraph, placeholderMap, ref totalContentControls, ref filledControls);
                }
                else if (entity is WTable table)
                {
                    ProcessTableForContentControls(table, placeholderMap, ref totalContentControls, ref filledControls);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing text box for content controls");
        }
    }

     private async Task ProcessSignaturePlaceholderAsync(MemoryStream docxStream, string signaturePath, Dictionary<string, string> placeholderMap)
     {
         try
         {
             _logger.LogInformation("=== STARTING OPENXML PROCESSING (Signature + SdtCell/SdtBlock Content Controls) ===");
            _logger.LogInformation("Processing signature placeholder with path: {SignaturePath}", signaturePath);

            string fullSignaturePath = string.Empty;
            byte[]? signatureBytes = null;
            string signatureFileName = string.Empty;

            // Method 1: Try to look up the FileReference from the database
            try
            {
                fullSignaturePath = await GetSignatureFilePath(signaturePath);
                if (!string.IsNullOrEmpty(fullSignaturePath) && File.Exists(fullSignaturePath))
                {
                    _logger.LogInformation("Found signature file via database lookup: {FullSignaturePath}", fullSignaturePath);
                    signatureBytes = File.ReadAllBytes(fullSignaturePath);
                    signatureFileName = SystemPath.GetFileName(fullSignaturePath);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Database lookup failed for signature file, trying fallback methods");
            }

            // Method 2: If database lookup failed, try to use the signaturePath directly as a file path
            if (signatureBytes == null && !string.IsNullOrEmpty(signaturePath))
            {
                // Check if signaturePath is already a full file path
                if (File.Exists(signaturePath))
                {
                    _logger.LogInformation("Using signaturePath directly as file path: {SignaturePath}", signaturePath);
                    signatureBytes = File.ReadAllBytes(signaturePath);
                    signatureFileName = SystemPath.GetFileName(signaturePath);
                    fullSignaturePath = signaturePath;
                }
                else
                {
                    // Try common signature file locations
                    var possiblePaths = new[]
                    {
                        SystemPath.Combine("uploads", "signature", signaturePath),
                        SystemPath.Combine("uploads", "signature", $"{signaturePath}.jpg"),
                        SystemPath.Combine("uploads", "signature", $"{signaturePath}.jpeg"),
                        SystemPath.Combine("uploads", "signature", $"{signaturePath}.png"),
                        SystemPath.Combine("uploads", "signature", $"{signaturePath}.gif"),
                        SystemPath.Combine("uploads", "signature", $"{signaturePath}.bmp")
                    };

                    foreach (var path in possiblePaths)
                    {
                        if (File.Exists(path))
                        {
                            _logger.LogInformation("Found signature file in common location: {Path}", path);
                            signatureBytes = File.ReadAllBytes(path);
                            signatureFileName = SystemPath.GetFileName(path);
                            fullSignaturePath = path;
                            break;
                        }
                    }
                }
            }

            // Method 3: Use fallback signature if available
            if (signatureBytes == null)
            {
                var fallbackPath = GetFallbackSignaturePath();
                if (!string.IsNullOrEmpty(fallbackPath) && File.Exists(fallbackPath))
                {
                    _logger.LogInformation("Using fallback signature file: {FallbackPath}", fallbackPath);
                    signatureBytes = File.ReadAllBytes(fallbackPath);
                    signatureFileName = SystemPath.GetFileName(fallbackPath);
                    fullSignaturePath = fallbackPath;
                }
            }

            // Method 4: Try to find the specific signature file by matching the signaturePath with available files
            if (signatureBytes == null)
            {
                var signatureDir = SystemPath.Combine("uploads", "signature");
                if (Directory.Exists(signatureDir))
                {
                    _logger.LogInformation("Searching for signature file matching: {SignaturePath}", signaturePath);
                    
                    // First, try to find exact match by filename (without extension)
                    var signatureFiles = Directory.GetFiles(signatureDir, "*.*", SearchOption.TopDirectoryOnly)
                        .Where(f => SystemPath.GetExtension(f).ToLower() == ".jpg" || 
                                   SystemPath.GetExtension(f).ToLower() == ".jpeg" || 
                                   SystemPath.GetExtension(f).ToLower() == ".png" ||
                                   SystemPath.GetExtension(f).ToLower() == ".gif" ||
                                   SystemPath.GetExtension(f).ToLower() == ".bmp")
                        .ToArray();

                    _logger.LogInformation("Found {Count} signature files in directory", signatureFiles.Length);
                    foreach (var file in signatureFiles)
                    {
                        _logger.LogInformation("Available signature file: {FileName}", SystemPath.GetFileName(file));
                    }

                    // Try to find a file that matches the signaturePath (could be filename or ID)
                    var matchingFile = signatureFiles.FirstOrDefault(f => 
                    {
                        var fileName = SystemPath.GetFileNameWithoutExtension(f);
                        var fileExtension = SystemPath.GetExtension(f);
                        var fullFileName = SystemPath.GetFileName(f);
                        
                        _logger.LogInformation("Checking file: {FileName} against signaturePath: {SignaturePath}", fileName, signaturePath);
                        
                        // Check for exact matches first
                        if (fileName.Equals(signaturePath, StringComparison.OrdinalIgnoreCase) ||
                            fullFileName.Equals(signaturePath, StringComparison.OrdinalIgnoreCase))
                        {
                            _logger.LogInformation("Exact match found: {FileName}", fileName);
                            return true;
                        }
                        
                        // Check if signaturePath is a GUID and matches the filename (without extension)
                        if (Guid.TryParse(signaturePath, out var guid) && fileName.Equals(guid.ToString(), StringComparison.OrdinalIgnoreCase))
                        {
                            _logger.LogInformation("GUID match found: {FileName} matches GUID {Guid}", fileName, guid);
                            return true;
                        }
                        
                        // Check for partial matches (contains)
                        if (fileName.Contains(signaturePath, StringComparison.OrdinalIgnoreCase) ||
                            signaturePath.Contains(fileName, StringComparison.OrdinalIgnoreCase))
                        {
                            _logger.LogInformation("Partial match found: {FileName} contains {SignaturePath}", fileName, signaturePath);
                            return true;
                        }
                        
                        return false;
                    });

                    if (matchingFile != null)
                    {
                        _logger.LogInformation("Found matching signature file: {MatchingFile}", matchingFile);
                        signatureBytes = File.ReadAllBytes(matchingFile);
                        signatureFileName = SystemPath.GetFileName(matchingFile);
                        fullSignaturePath = matchingFile;
                    }
                    else
                    {
                        _logger.LogWarning("No matching signature file found for: {SignaturePath}", signaturePath);
                        _logger.LogWarning("Available files: {AvailableFiles}", string.Join(", ", signatureFiles.Select(f => SystemPath.GetFileName(f))));
                    }
                }
            }

            if (signatureBytes == null)
            {
                _logger.LogWarning("Could not find any signature file. Tried database lookup, direct path, common locations, and fallback. Signature will not be inserted.");
                return;
            }

            _logger.LogInformation("Using signature file: {FullSignaturePath}", fullSignaturePath);
            _logger.LogInformation("Signature file size: {FileSize} bytes", signatureBytes.Length);

            // Clean up the signature image before inserting
            _logger.LogInformation("Cleaning up signature image: {FileName}", signatureFileName);
            var cleanedSignatureBytes = _signatureCleanupService.CleanupSignature(signatureBytes, signatureFileName);

             // Process signature using OpenXML (also fills SdtCell/SdtBlock content controls)
             bool signatureFound = await ProcessSignatureWithOpenXML(docxStream, cleanedSignatureBytes, signatureFileName, placeholderMap);
            
            if (signatureFound)
            {
                _logger.LogInformation("=== SIGNATURE PROCESSING COMPLETE - SUCCESS ===");
            }
            else
            {
                _logger.LogWarning("=== SIGNATURE PROCESSING COMPLETE - FAILED ===");
                _logger.LogWarning("Could not find or process signature content control in the document");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inserting signature image: {SignaturePath}", signaturePath);
        }
    }

    private bool IsSignatureControl(string tagName, string title)
    {
        // Check for exact match with "Signature" tag (case-insensitive)
        var tagLower = tagName.ToLower();
        var titleLower = title.ToLower();
        
        var isSignature = tagLower == "signature" || 
                         tagLower.Contains("signature") || tagLower.Contains("sig") ||
                         titleLower.Contains("signature") || titleLower.Contains("sig") ||
                         tagLower.Contains("sign") || titleLower.Contains("sign") ||
                         tagLower.Contains("authorized") || titleLower.Contains("authorized") ||
                         tagLower.Contains("signatory") || titleLower.Contains("signatory");
        
        _logger.LogInformation("Checking if control is signature - Tag: '{TagName}', Title: '{Title}', IsSignature: {IsSignature}", 
            tagName, title, isSignature);
        
        return isSignature;
    }

    private bool InsertSignatureIntoControl(InlineContentControl control, byte[] signatureBytes, WordDocument wordDoc)
    {
        try
        {
            _logger.LogInformation("Attempting to insert signature into control of type: {Type}", control.GetType().Name);
            
            // Clear the existing content
            control.ParagraphItems.Clear();
            
            // Insert the image using byte array
            using var imageStream = new MemoryStream(signatureBytes);
            var picture = new WPicture(wordDoc);
            picture.LoadImage(imageStream);
            
            // Set appropriate dimensions for signature
            picture.Width = 200; // Increased width for better visibility
            picture.Height = 100; // Increased height for better visibility
            
            // Set image properties
            picture.HorizontalAlignment = ShapeHorizontalAlignment.Left;
            picture.VerticalAlignment = ShapeVerticalAlignment.Top;
            
            // Add the picture to the content control
            control.ParagraphItems.Add(picture);
            
            _logger.LogInformation("Successfully inserted signature image into {Type} with dimensions {Width}x{Height}", 
                control.GetType().Name, picture.Width, picture.Height);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inserting signature into control of type: {Type}", control.GetType().Name);
            return false;
        }
    }

    private async Task<string> GetSignatureFilePath(string fileId)
    {
        try
        {
            _logger.LogInformation("Looking up FileReference for FileId: {FileId}", fileId);
            
            // Parse the fileId as a GUID
            if (!Guid.TryParse(fileId, out var fileGuid))
            {
                _logger.LogWarning("Invalid FileId format: {FileId}", fileId);
                return string.Empty; // Don't use fallback, let the user know the signature is invalid
            }

            // Look up the FileReference from the database
            var allFileReferences = await _fileReferenceRepository.GetAllAsync();
            var fileReference = allFileReferences.FirstOrDefault(fr => fr.Id == fileGuid);

            if (fileReference == null)
            {
                _logger.LogWarning("FileReference not found for FileId: {FileId}", fileId);
                return string.Empty; // Don't use fallback, let the user know the signature is invalid
            }

            _logger.LogInformation("Found FileReference - FileName: {FileName}, FilePath: {FilePath}", 
                fileReference.FileName, fileReference.FilePath);

            // Check if the file actually exists
            if (!File.Exists(fileReference.FilePath))
            {
                _logger.LogWarning("File does not exist at path: {FilePath}", fileReference.FilePath);
                return string.Empty; // Don't use fallback, let the user know the signature file is missing
            }

            // Return the full file path
            return fileReference.FilePath;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error looking up FileReference for FileId: {FileId}", fileId);
            return string.Empty; // Don't use fallback, let the user know there was an error
        }
    }

    private string GetFallbackSignaturePath()
    {
        try
        {
            _logger.LogInformation("Looking for fallback signature file");
            
            // Look for any existing signature file in the uploads/signature directory
            var signatureDir = SystemPath.Combine("uploads", "signature");
            if (Directory.Exists(signatureDir))
            {
                var signatureFiles = Directory.GetFiles(signatureDir, "*.*", SearchOption.TopDirectoryOnly)
                    .Where(f => SystemPath.GetExtension(f).ToLower() == ".jpg" || 
                               SystemPath.GetExtension(f).ToLower() == ".jpeg" || 
                               SystemPath.GetExtension(f).ToLower() == ".png")
                    .ToArray();

                if (signatureFiles.Length > 0)
                {
                    var fallbackFile = signatureFiles[0];
                    _logger.LogInformation("Using fallback signature file: {FilePath}", fallbackFile);
                    return fallbackFile;
                }
            }

            _logger.LogWarning("No fallback signature file found");
            return string.Empty;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting fallback signature path");
            return string.Empty;
        }
    }

    /// <summary>
     /// Process signature using OpenXML - handles picture content controls (Signature) AND SdtCell/SdtBlock text content controls
    /// </summary>
     private async Task<bool> ProcessSignatureWithOpenXML(MemoryStream docxStream, byte[] cleanedImageBytes, string signatureFileName, Dictionary<string, string> placeholderMap)
    {
        try
        {
            _logger.LogInformation("Processing signature with OpenXML approach - targeting picture content controls");
            
            using var wordDoc = WordprocessingDocument.Open(docxStream, true);
            var mainPart = wordDoc.MainDocumentPart;
            
            if (mainPart?.Document == null)
            {
                _logger.LogWarning("Main document part or document is null");
                return false;
            }
            
            // Look for all structured document tags (content controls)
            var sdtElements = mainPart.Document.Descendants<SdtElement>().ToList();
            _logger.LogInformation("Found {Count} SDT elements in document", sdtElements.Count);

            // Log all SDT elements and their tags for debugging
            foreach (var sdt in sdtElements)
            {
                var tag = sdt.SdtProperties?.GetFirstChild<Tag>()?.Val?.Value;
                var hasDrawing = sdt.Descendants<DocumentFormat.OpenXml.Wordprocessing.Drawing>().Any();
                var hasBlip = sdt.Descendants<DocumentFormat.OpenXml.Drawing.Blip>().Any();
                _logger.LogInformation("SDT Element - Tag: '{Tag}', ElementType: {ElementType}, HasDrawing: {HasDrawing}, HasBlip: {HasBlip}", 
                    tag ?? "NO_TAG", sdt.GetType().Name, hasDrawing, hasBlip);
            }

            foreach (var sdt in sdtElements)
            {
                var tag = sdt.SdtProperties?.GetFirstChild<Tag>()?.Val?.Value;
                
                if (tag == null)
                {
                    _logger.LogWarning("Encountered SDT element without tag. Skipping.");
                    continue;
                }

                _logger.LogInformation("Processing SDT with tag: {Tag}", tag);

                if (tag.Trim() == "Signature")
                {
                    try
                    {
                        _logger.LogInformation("Found Signature tag, checking if it's a picture content control");
                        _logger.LogInformation("SDT element type: {SdtType}", sdt.GetType().Name);
                        _logger.LogInformation("SDT descendants count: {DescendantsCount}", sdt.Descendants().Count());

                        // Check if this is a picture content control by looking for drawing elements or blips
                        bool isPictureContentControl = sdt.Descendants<DocumentFormat.OpenXml.Wordprocessing.Drawing>().Any() ||
                                                      sdt.Descendants<DocumentFormat.OpenXml.Drawing.Blip>().Any();

                        _logger.LogInformation("Is picture content control: {IsPicture}", isPictureContentControl);

                        if (isPictureContentControl)
                        {
                            _logger.LogInformation("Processing as picture content control");
                            
                            // Method 1: Look for existing image blip to replace
                            var blip = sdt.Descendants<DocumentFormat.OpenXml.Drawing.Blip>().FirstOrDefault();
                            if (blip != null)
                            {
                                _logger.LogInformation("Found existing blip element, attempting to replace image");
                                var imagePartId = blip.Embed?.Value;
                                if (imagePartId != null)
                                {
                                    var imagePart = (ImagePart)mainPart.GetPartById(imagePartId);

                                    // Use the cleaned image bytes
                                    using var imgStream = new MemoryStream(cleanedImageBytes);
                                    imagePart.FeedData(imgStream);
                                    _logger.LogInformation("Successfully replaced Signature image with cleaned version");
                                    return true;
                                }
                            }
                            
                            // Method 2: Look for drawing element with blip
                            var drawing = sdt.Descendants<DocumentFormat.OpenXml.Wordprocessing.Drawing>().FirstOrDefault();
                            if (drawing != null)
                            {
                                _logger.LogInformation("Found drawing element, attempting to process");
                                var drawingBlip = drawing.Descendants<DocumentFormat.OpenXml.Drawing.Blip>().FirstOrDefault();
                                if (drawingBlip?.Embed?.Value != null)
                                {
                                    _logger.LogInformation("Found blip in drawing element, attempting to replace image");
                                    var imagePartId = drawingBlip.Embed.Value;
                                    var imagePart = (ImagePart)mainPart.GetPartById(imagePartId);

                                    // Use the cleaned image bytes
                                    using var imgStream = new MemoryStream(cleanedImageBytes);
                                    imagePart.FeedData(imgStream);
                                    _logger.LogInformation("Successfully replaced Signature image using drawing element");
                                    return true;
                                }
                            }
                            
                            // Method 3: If no existing image found, try to insert a new one
                            _logger.LogInformation("No existing image found in picture content control, attempting to insert new signature image");
                            var success = await InsertNewSignatureImage(mainPart, sdt, cleanedImageBytes, signatureFileName);
                            if (success)
                            {
                                _logger.LogInformation("Successfully inserted new signature image into picture content control");
                                return true;
                            }
                        }
                        else
                        {
                            _logger.LogWarning("Signature tag found but not in a picture content control");
                            _logger.LogWarning("Available descendants in SDT: {Descendants}", string.Join(", ", sdt.Descendants().Select(d => d.GetType().Name)));
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error replacing signature image in OpenXML");
                    }
                }
                else
                {
                    // ✅ ONLY fill SdtCell and SdtBlock (Syncfusion already handles SdtRun!)
                    // Check the SDT type first
                    var sdtContentRun = sdt.Elements<SdtContentRun>().FirstOrDefault();
                    var sdtContentBlock = sdt.Elements<SdtContentBlock>().FirstOrDefault();
                    var sdtContentCell = sdt.Elements<SdtContentCell>().FirstOrDefault();
                    
                    // SKIP SdtRun types - Syncfusion already filled these
                    if (sdtContentRun != null)
                    {
                        _logger.LogInformation("⏭️ [OPENXML] Skipping SdtRun content control '{Tag}' - already filled by Syncfusion", tag);
                        continue;
                    }
                    
                    // ONLY process SdtBlock and SdtCell
                    if (placeholderMap.TryGetValue(tag, out var value) && !string.IsNullOrEmpty(value))
                    {
                        _logger.LogInformation("🔍 [OPENXML] Found value for tag '{Tag}': {Value}", tag, value);
                        
                        DocumentFormat.OpenXml.OpenXmlElement? sdtContent = sdtContentBlock as DocumentFormat.OpenXml.OpenXmlElement 
                            ?? sdtContentCell as DocumentFormat.OpenXml.OpenXmlElement;
                        
                        if (sdtContent != null)
                        {
                            // If this cell/block contains nested SdtRun content controls, they were already filled by Syncfusion.
                            // To avoid duplicates (e.g., name appearing twice), skip filling here.
                            var hasNestedSdtRun = sdtContent
                                .Descendants<DocumentFormat.OpenXml.Wordprocessing.SdtRun>()
                                .Any();
                            if (hasNestedSdtRun)
                            {
                                _logger.LogInformation("⏭️ [OPENXML] Skipping tag '{Tag}' in SdtCell/SdtBlock because nested SdtRun exists (already filled by Syncfusion)", tag);
                                continue;
                            }

                            // Find all paragraphs in the content
                            var paragraphs = sdtContent.Descendants<DocumentFormat.OpenXml.Wordprocessing.Paragraph>().ToList();
                            
                            if (paragraphs.Any())
                            {
                                // Clear all paragraphs except the first one
                                foreach (var p in paragraphs.Skip(1))
                                {
                                    p.Remove();
                                }
                                
                                // Update the first paragraph with our value
                                var firstParagraph = paragraphs.First();
                                
                                // Remove all existing runs (clear previously rendered plain text)
                                firstParagraph.RemoveAllChildren<DocumentFormat.OpenXml.Wordprocessing.Run>();
                                // Also clear any nested content control runs if present
                                firstParagraph.RemoveAllChildren<DocumentFormat.OpenXml.Wordprocessing.SdtRun>();
                                
                                // Add new run with our value
                                var run = new DocumentFormat.OpenXml.Wordprocessing.Run();
                                var text = new DocumentFormat.OpenXml.Wordprocessing.Text(value);
                                run.Append(text);
                                firstParagraph.Append(run);
                                
                                _logger.LogInformation("✅ [OPENXML] Successfully filled {SdtType} content control '{Tag}' with value: {Value}", 
                                    sdtContent.GetType().Name, tag, value);
                            }
                            else
                            {
                                // No paragraphs exist, create a new one
                                var paragraph = new DocumentFormat.OpenXml.Wordprocessing.Paragraph();
                                var run = new DocumentFormat.OpenXml.Wordprocessing.Run();
                                var text = new DocumentFormat.OpenXml.Wordprocessing.Text(value);
                                run.Append(text);
                                paragraph.Append(run);
                                sdtContent.Append(paragraph);
                                
                                _logger.LogInformation("✅ [OPENXML] Created new paragraph and filled {SdtType} content control '{Tag}' with value: {Value}", 
                                    sdtContent.GetType().Name, tag, value);
                            }
                        }
                        else
                        {
                            _logger.LogWarning("⚠️ [OPENXML] Could not find content element for SDT with tag: {Tag}, type: {SdtType}", 
                                tag, sdt.GetType().Name);
                        }
                    }
                    else
                    {
                        _logger.LogInformation("🔍 [OPENXML] No value found for tag '{Tag}' in placeholder map (available keys: {Keys})", 
                            tag, string.Join(", ", placeholderMap.Keys.Take(10)));
                    }
                }
            }

            // Also look for text placeholders that might contain signature references
            var allTextElements = mainPart.Document?.Descendants<DocumentFormat.OpenXml.Wordprocessing.Text>().ToList() ?? new List<DocumentFormat.OpenXml.Wordprocessing.Text>();
            var signatureTextElements = allTextElements.Where(t => t.Text?.Contains("Signature") == true || t.Text?.Contains("{{Signature}}") == true).ToList();
            if (signatureTextElements.Any())
            {
                _logger.LogInformation("Found {Count} text elements containing 'Signature' references", signatureTextElements.Count);
                foreach (var textElement in signatureTextElements)
                {
                    _logger.LogInformation("Text element contains: {Text}", textElement.Text);
                }
            }

            // Check if there are any Signature content controls at all (even if not picture controls)
            var signatureControls = sdtElements.Where(sdt => 
            {
                var tag = sdt.SdtProperties?.GetFirstChild<Tag>()?.Val?.Value;
                return tag?.Trim() == "Signature";
            }).ToList();

            if (signatureControls.Any())
            {
                _logger.LogWarning("Found {Count} Signature content controls but none are picture content controls", signatureControls.Count);
                foreach (var control in signatureControls)
                {
                    var hasDrawing = control.Descendants<DocumentFormat.OpenXml.Wordprocessing.Drawing>().Any();
                    var hasBlip = control.Descendants<DocumentFormat.OpenXml.Drawing.Blip>().Any();
                    _logger.LogWarning("Signature control - HasDrawing: {HasDrawing}, HasBlip: {HasBlip}, Type: {Type}", 
                        hasDrawing, hasBlip, control.GetType().Name);
                }
            }
            else
            {
                _logger.LogWarning("No content controls with 'Signature' tag found in the document");
            }

            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing signature with OpenXML");
            return false;
        }
    }

    /// <summary>
    /// Insert a new signature image into an empty content control
    /// </summary>
    private Task<bool> InsertNewSignatureImage(MainDocumentPart mainPart, SdtElement sdt, byte[] imageBytes, string fileName)
    {
        try
        {
            _logger.LogInformation("Attempting to insert new signature image into content control");
            
            // Determine image format based on file extension
            var extension = SystemPath.GetExtension(fileName).ToLower();
            var imageType = extension switch
            {
                ".jpg" or ".jpeg" => ImagePartType.Jpeg,
                ".png" => ImagePartType.Png,
                ".gif" => ImagePartType.Gif,
                ".bmp" => ImagePartType.Bmp,
                _ => ImagePartType.Jpeg
            };

            // Add image part to the document
            var imagePart = mainPart.AddImagePart(imageType);
            using (var imageStream = new MemoryStream(imageBytes))
            {
                imagePart.FeedData(imageStream);
            }

            // Get the relationship ID
            var imagePartId = mainPart.GetIdOfPart(imagePart);
            
            _logger.LogInformation("Added image part with ID: {ImagePartId}", imagePartId);

            // Create a new paragraph with the image
            var paragraph = new DocumentFormat.OpenXml.Wordprocessing.Paragraph();
            var run = new DocumentFormat.OpenXml.Wordprocessing.Run();
            
            // Create the drawing element
            var drawing = new DocumentFormat.OpenXml.Wordprocessing.Drawing();
            
            // Create the inline element
            var inline = new DocumentFormat.OpenXml.Drawing.Wordprocessing.Inline();
            inline.DistanceFromTop = 0;
            inline.DistanceFromBottom = 0;
            inline.DistanceFromLeft = 0;
            inline.DistanceFromRight = 0;
            
            // Set the size (you can adjust these values as needed)
            var extent = new DocumentFormat.OpenXml.Drawing.Wordprocessing.Extent();
            extent.Cx = 2000000; // Width in EMUs (about 2 inches)
            extent.Cy = 500000;  // Height in EMUs (about 0.5 inches)
            inline.Append(extent);
            
            // Create the graphic element
            var graphic = new DocumentFormat.OpenXml.Drawing.Graphic();
            var graphicData = new DocumentFormat.OpenXml.Drawing.GraphicData();
            graphicData.Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture";
            
            // Create the picture element
            var picture = new DocumentFormat.OpenXml.Drawing.Pictures.Picture();
            
            // Create the nonVisualPictureProperties
            var nonVisualPictureProperties = new DocumentFormat.OpenXml.Drawing.Pictures.NonVisualPictureProperties();
            var nonVisualDrawingProperties = new DocumentFormat.OpenXml.Drawing.Pictures.NonVisualDrawingProperties();
            nonVisualDrawingProperties.Id = 1;
            nonVisualDrawingProperties.Name = "Signature";
            nonVisualPictureProperties.Append(nonVisualDrawingProperties);
            nonVisualPictureProperties.Append(new DocumentFormat.OpenXml.Drawing.Pictures.NonVisualPictureDrawingProperties());
            picture.Append(nonVisualPictureProperties);
            
            // Create the blip fill
            var blipFill = new DocumentFormat.OpenXml.Drawing.Pictures.BlipFill();
            var blip = new Blip();
            blip.Embed = imagePartId;
            blipFill.Append(blip);
            
            // Create the stretch
            var stretch = new Stretch();
            var fillRectangle = new FillRectangle();
            stretch.Append(fillRectangle);
            blipFill.Append(stretch);
            picture.Append(blipFill);
            
            // Create the shape properties
            var shapeProperties = new DocumentFormat.OpenXml.Drawing.Pictures.ShapeProperties();
            var transform2D = new DocumentFormat.OpenXml.Drawing.Transform2D();
            var offset = new DocumentFormat.OpenXml.Drawing.Offset();
            offset.X = 0;
            offset.Y = 0;
            transform2D.Append(offset);
            var extents = new DocumentFormat.OpenXml.Drawing.Extents();
            extents.Cx = 2000000;
            extents.Cy = 500000;
            transform2D.Append(extents);
            shapeProperties.Append(transform2D);
            
            // Create the preset geometry
            var presetGeometry = new DocumentFormat.OpenXml.Drawing.PresetGeometry();
            presetGeometry.Preset = DocumentFormat.OpenXml.Drawing.ShapeTypeValues.Rectangle;
            presetGeometry.Append(new DocumentFormat.OpenXml.Drawing.AdjustValueList());
            shapeProperties.Append(presetGeometry);
            
            // Create the solid fill
            var solidFill = new DocumentFormat.OpenXml.Drawing.SolidFill();
            var schemeColor = new DocumentFormat.OpenXml.Drawing.SchemeColor();
            schemeColor.Val = DocumentFormat.OpenXml.Drawing.SchemeColorValues.Background1;
            solidFill.Append(schemeColor);
            shapeProperties.Append(solidFill);
            
            // Create the outline
            var outline = new DocumentFormat.OpenXml.Drawing.Outline();
            var noFill = new DocumentFormat.OpenXml.Drawing.NoFill();
            outline.Append(noFill);
            shapeProperties.Append(outline);
            
            picture.Append(shapeProperties);
            graphicData.Append(picture);
            graphic.Append(graphicData);
            inline.Append(graphic);
            drawing.Append(inline);
            
            run.Append(drawing);
            paragraph.Append(run);
            
            // Clear existing content and add the new paragraph
            // For SdtElement, we need to find the content block differently
            var contentBlock = sdt.Descendants<SdtContentBlock>().FirstOrDefault();
            if (contentBlock != null)
            {
                contentBlock.RemoveAllChildren();
                contentBlock.Append(paragraph);
            }
            else
            {
                // If no content block found, try to append to the element directly
                sdt.Append(paragraph);
            }
            
            _logger.LogInformation("Successfully inserted new signature image into content control");
            return Task.FromResult(true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inserting new signature image");
            return Task.FromResult(false);
        }
    }

    private async Task<Guid?> GetSignatureIdFromPath(string? signaturePath)
    {
        if (string.IsNullOrEmpty(signaturePath))
            return null;

        // Try to parse as GUID first
        if (Guid.TryParse(signaturePath, out var signatureId))
            return signatureId;

        // If not a GUID, try to find the signature by name
        try
        {
            var signatures = await _fileReferenceRepository.GetAllAsync();
            var signature = signatures.FirstOrDefault(s => 
                s.FileName?.Contains(signaturePath, StringComparison.OrdinalIgnoreCase) == true);
            
            return signature?.Id;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error looking up signature ID for path: {SignaturePath}", signaturePath);
            return null;
        }
    }

    private async Task StoreGeneratedLetter(DynamicTabDto tab, EmployeeDto employee, DocumentTemplate template, Guid? signatureId, byte[] letterBytes, Dictionary<string, object> employeeData)
    {
        try
        {
            _logger.LogInformation("Storing generated letter for employee: {EmployeeId}, template: {TemplateId}", employee.EmployeeId, template.Id);

            // Create file reference for the generated letter
            var fileName = $"{employee.EmployeeId}_{tab.Name.Replace(" ", "_")}_{DateTime.Now:yyyyMMdd_HHmmss}.docx";
            var filePath = SystemPath.Combine("uploads", "generated", tab.Id, fileName);
            
            // Ensure directory exists
            var directory = SystemPath.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            // Write the file
            await File.WriteAllBytesAsync(filePath, letterBytes);

            // Get admin user as fallback for system-generated files
            var adminUser = await _userRepository.FirstOrDefaultAsync(u => u.Email == "admin@collabera.com");
            var uploadedById = adminUser?.Id ?? throw new InvalidOperationException("Admin user not found for file upload");
            
            // Create file reference
            var fileReference = new FileReference
            {
                Id = Guid.NewGuid(),
                FileName = fileName,
                FilePath = filePath,
                FileSize = letterBytes.Length,
                MimeType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                Category = "document",
                SubCategory = "generated",
                UploadedBy = uploadedById,
                UploadedAt = DateTime.UtcNow
            };

            await _fileReferenceRepository.AddAsync(fileReference);

            // Create metadata
            var metadata = new Dictionary<string, object>
            {
                ["EmployeeId"] = employee.EmployeeId,
                ["EmployeeName"] = employee.Name,
                ["TemplateId"] = template.Id.ToString(),
                ["TemplateName"] = template.Name,
                ["GeneratedAt"] = DateTime.UtcNow.ToString("O"),
                ["TabId"] = tab.Id,
                ["TabName"] = tab.Name,
                ["EmployeeData"] = employeeData
            };

            if (signatureId.HasValue)
            {
                metadata["SignatureId"] = signatureId.Value.ToString();
            }

            // Create generated document record
            var generatedDocument = new GeneratedDocument
            {
                Id = Guid.NewGuid(),
                LetterTypeDefinitionId = Guid.Parse(tab.Id),
                TemplateId = template.Id,
                SignatureId = signatureId,
                FileId = fileReference.Id,
                GeneratedBy = uploadedById, // Use admin user for system-generated files
                CreatedBy = uploadedById, // Use admin user for system-generated files
                FileName = fileName,
                GeneratedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
                Metadata = JsonSerializer.Serialize(metadata)
            };

            await _generatedDocumentRepository.AddAsync(generatedDocument);

            _logger.LogInformation("Successfully stored generated letter: {FileName} with ID: {DocumentId}", fileName, generatedDocument.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error storing generated letter for employee: {EmployeeId}", employee.EmployeeId);
            throw;
        }
    }
}