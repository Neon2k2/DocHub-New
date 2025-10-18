using DocHub.Core.Interfaces;
using DocHub.Core.Interfaces.Repositories;
using DocHub.Core.Entities;
using DocHub.Shared.DTOs.Emails;
using DocHub.Shared.DTOs.Common;
using DocHub.Shared.DTOs.Files;
using DocHub.Shared.DTOs.Tabs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using SendGrid;
using SendGrid.Helpers.Mail;
using DocHub.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;

namespace DocHub.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class EmailController : ControllerBase
{
    private readonly IEmailService _emailService;
    private readonly IUserManagementService _userManagementService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<EmailController> _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly IEmailJobRepository _emailJobRepository;

    public EmailController(IEmailService emailService, IUserManagementService userManagementService, IConfiguration configuration, ILogger<EmailController> logger, IServiceProvider serviceProvider, IEmailJobRepository emailJobRepository)
    {
        _emailService = emailService;
        _userManagementService = userManagementService;
        _configuration = configuration;
        _logger = logger;
        _serviceProvider = serviceProvider;
        _emailJobRepository = emailJobRepository;
    }

    [HttpGet("jobs")]
    public async Task<ActionResult<ApiResponse<IEnumerable<EmailJobDto>>>> GetEmailJobs([FromQuery] GetEmailJobsRequest request)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            _logger.LogInformation("📧 [EMAIL-CONTROLLER] Getting email jobs with page {Page}, pageSize {PageSize}", request.Page, request.PageSize);
            
            // Validate and limit page size
            if (request.PageSize <= 0 || request.PageSize > 100)
            {
                request.PageSize = 20; // Default page size
            }
            
            if (request.Page <= 0)
            {
                request.Page = 1;
            }

            var userId = GetCurrentUserId();
            _logger.LogInformation("📧 [EMAIL-CONTROLLER] User ID: {UserId}", userId);
            
            // Set default date range to reduce query size if not provided
            request.FromDate ??= DateTime.UtcNow.AddDays(-30);
            request.ToDate ??= DateTime.UtcNow;

            // Add timeout to prevent hanging requests
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            var emailJobs = await _emailService.GetEmailJobsAsync(request, userId, cts.Token);
            
            stopwatch.Stop();
            _logger.LogInformation("✅ [EMAIL-CONTROLLER] Successfully retrieved {Count} email jobs in {ElapsedMs}ms", 
                emailJobs.Count(), stopwatch.ElapsedMilliseconds);
            return Ok(ApiResponse<IEnumerable<EmailJobDto>>.SuccessResult(emailJobs));
        }
        catch (OperationCanceledException ex) when (ex.CancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("⏰ [EMAIL-CONTROLLER] Request timeout getting email jobs");
            return Ok(ApiResponse<IEnumerable<EmailJobDto>>.SuccessResult(new List<EmailJobDto>()));
        }
        catch (TimeoutException ex)
        {
            _logger.LogWarning(ex, "⏰ [EMAIL-CONTROLLER] Request timeout getting email jobs");
            return Ok(ApiResponse<IEnumerable<EmailJobDto>>.SuccessResult(new List<EmailJobDto>()));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [EMAIL-CONTROLLER] Error getting email jobs");
            // Return empty list instead of error for now to prevent 404 in frontend
            return Ok(ApiResponse<IEnumerable<EmailJobDto>>.SuccessResult(new List<EmailJobDto>()));
        }
    }

    [HttpGet("stats")]
    public async Task<ActionResult<ApiResponse<object>>> GetEmailStats()
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            _logger.LogInformation("📧 [EMAIL-STATS] Getting overall email statistics");
            
            var userId = GetCurrentUserId();
            _logger.LogInformation("📧 [EMAIL-STATS] User ID: {UserId}", userId);
            
            // Get email statistics using the repository directly for better performance
            var emailQuery = _emailJobRepository.GetQueryable();
            
            // Filter by user if not admin (you might want to add admin check here)
            // For now, let's get all email stats
            
            var totalEmails = await emailQuery.CountAsync();
            var pendingEmails = await emailQuery.CountAsync(ej => ej.Status == "pending" || ej.Status == "sending");
            var deliveredEmails = await emailQuery.CountAsync(ej => ej.Status == "delivered" || ej.Status == "sent");
            var failedEmails = await emailQuery.CountAsync(ej => ej.Status == "bounced" || ej.Status == "dropped" || ej.Status == "failed");
            
            stopwatch.Stop();
            _logger.LogInformation("✅ [EMAIL-STATS] Successfully retrieved email statistics in {ElapsedMs}ms", stopwatch.ElapsedMilliseconds);
            
            var stats = new
            {
                totalEmails,
                pendingEmails,
                deliveredEmails,
                failedEmails,
                lastUpdated = DateTime.UtcNow
            };
            
            return Ok(ApiResponse<object>.SuccessResult(stats));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [EMAIL-STATS] Error getting email statistics");
            return StatusCode(500, ApiResponse<object>.ErrorResult("Failed to get email statistics"));
        }
    }

    [HttpPost("{tabId}/send-email")]
    public async Task<ActionResult<ApiResponse<EmailJobDto>>> SendEmailWithPdf(string tabId, [FromBody] SendEmailWithPdfRequest request)
    {
        try
        {
            _logger.LogInformation("📧 [SEND-EMAIL] Received request for tab: {TabId}, employee: {EmployeeId}", tabId, request.EmployeeId);
            
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<EmailJobDto>.ErrorResult("Invalid request data"));
            }

            var userId = GetCurrentUserId();
            
            // For dynamic employee data, we don't need to look up users
            // The employee data comes from the Excel upload and is passed in the request
            string employeeName = "Employee";
            string employeeEmail = "";
            
            // Try to get employee data from the request
            if (request.EmployeeData != null)
            {
                // Try common name field names
                var nameFields = new[] { "name", "Name", "full_name", "FullName", "empname", "EMP NAME" };
                foreach (var fieldName in nameFields)
                {
                    if (request.EmployeeData.TryGetValue(fieldName, out var nameValue) && !string.IsNullOrEmpty(nameValue?.ToString()))
                    {
                        employeeName = nameValue.ToString()!;
                        break;
                    }
                }
                
                // Try common email field names
                var emailFields = new[] { "email", "Email", "email_address", "EmailAddress", "EMAIL" };
                foreach (var fieldName in emailFields)
                {
                    if (request.EmployeeData.TryGetValue(fieldName, out var emailValue) && !string.IsNullOrEmpty(emailValue?.ToString()))
                    {
                        employeeEmail = emailValue.ToString()!;
                        break;
                    }
                }
            }
            
            // Validate that we have the required employee data
            if (string.IsNullOrEmpty(employeeEmail))
            {
                return BadRequest(ApiResponse<EmailJobDto>.ErrorResult("Employee email is required"));
            }

            // Get signature information if provided
            string? signatureName = null;
            if (!string.IsNullOrEmpty(request.SignaturePath))
            {
                try
                {
                    // Get signature name from the database
                    var signatureRepository = _serviceProvider.GetRequiredService<IRepository<Signature>>();
                    var signature = await signatureRepository.GetByIdAsync(Guid.Parse(request.SignaturePath));
                    signatureName = signature?.Name;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to get signature information for ID: {SignatureId}", request.SignaturePath);
                }
            }

            // Create email job
            var emailJob = new EmailJob
            {
                Id = Guid.NewGuid(),
                LetterTypeDefinitionId = Guid.Parse(tabId),
                Subject = request.Subject,
                Content = request.Content,
                Status = "pending",
                SentBy = Guid.Parse(userId),
                RecipientEmail = employeeEmail,
                RecipientName = employeeName,
                SignatureId = !string.IsNullOrEmpty(request.SignaturePath) ? Guid.Parse(request.SignaturePath) : null,
                SignatureName = signatureName,
                TrackingId = Guid.NewGuid().ToString("N")[..16], // Generate tracking ID
                RetryCount = 0,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            // Generate PDF letter and add to attachments
            var allAttachments = new List<EmailAttachmentRequest>();
            
            // Add PDF letter - either use existing one or generate new one
            try
            {
                byte[]? pdfBytes = null;
                
                // Determine a descriptive file name using the tab's display name
                string attachmentBaseName = "Document";
                try
                {
                    var letterTypeRepository = _serviceProvider.GetRequiredService<ILetterTypeDefinitionRepository>();
                    var letterType = await letterTypeRepository.GetByIdAsync(Guid.Parse(tabId));
                    var tabDisplayName = letterType?.DisplayName ?? letterType?.TypeKey ?? "Document";
                    // Sanitize to a filesystem/email-safe token
                    attachmentBaseName = Regex.Replace(tabDisplayName, "[^A-Za-z0-9]+", "_").Trim('_');
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to resolve tab name for attachment; defaulting to 'Document'");
                }
                
                // If existing PDF base64 is provided, use it directly
                if (!string.IsNullOrEmpty(request.ExistingPdfBase64))
                {
                    _logger.LogInformation("📄 [SEND-EMAIL] Using existing PDF base64 data, size: {Size} characters", request.ExistingPdfBase64.Length);
                    try
                    {
                        pdfBytes = Convert.FromBase64String(request.ExistingPdfBase64);
                        _logger.LogInformation("✅ [SEND-EMAIL] Successfully converted base64 to PDF bytes, size: {Size} bytes", pdfBytes.Length);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "⚠️ [SEND-EMAIL] Failed to convert base64 to PDF bytes");
                        pdfBytes = null;
                    }
                }
                // If existing PDF URL is provided, download and use it (fallback for backward compatibility)
                else if (!string.IsNullOrEmpty(request.ExistingPdfUrl))
                {
                    _logger.LogInformation("📄 [SEND-EMAIL] Using existing PDF URL: {PdfUrl}", request.ExistingPdfUrl);
                    pdfBytes = await DownloadExistingPdfAsync(request.ExistingPdfUrl);
                }
                
                // If no existing PDF or conversion/download failed, generate new one
                if (pdfBytes == null)
                {
                    _logger.LogInformation("📄 [SEND-EMAIL] Generating new PDF for employee {EmployeeName}", employeeName);
                    pdfBytes = await GeneratePdfLetterAsync(tabId, request.TemplateId, request.SignaturePath, request.EmployeeData);
                }
                
                if (pdfBytes != null)
                {
                    allAttachments.Add(new EmailAttachmentRequest
                    {
                        FileName = $"{attachmentBaseName}_{Regex.Replace(employeeName, "[^A-Za-z0-9]+", "_").Trim('_')}.pdf",
                        Content = Convert.ToBase64String(pdfBytes),
                        MimeType = "application/pdf"
                    });
                    _logger.LogInformation("✅ [SEND-EMAIL] PDF added to email attachments for employee {EmployeeName}", employeeName);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to add PDF letter for employee {EmployeeName}", employeeName);
            }
            
            // Add extra attachments
            if (request.ExtraAttachments != null)
            {
                allAttachments.AddRange(request.ExtraAttachments);
            }
            
            // Send email with all attachments
            var attachmentsJson = JsonSerializer.Serialize(allAttachments);
            var sendGridMessageId = await SendEmailDirectlyAsync(request.Subject, request.Content ?? string.Empty, employeeEmail, employeeName, attachmentsJson, request.Cc);
            
            // Update email job status
            emailJob.Status = "sent";
            emailJob.SentAt = DateTime.UtcNow;
            emailJob.UpdatedAt = DateTime.UtcNow;
            emailJob.SendGridMessageId = sendGridMessageId;
            emailJob.Attachments = attachmentsJson; // Store attachments JSON

            // Save email job to database
            _logger.LogInformation("📧 [SEND-EMAIL] Saving email job to database...");
            var savedEmailJob = await _emailService.CreateEmailJobAsync(emailJob);
            _logger.LogInformation("📧 [SEND-EMAIL] ✅ Email job saved with ID: {EmailJobId}", savedEmailJob.Id);

            // Create GeneratedDocument record for dashboard statistics
            _logger.LogInformation("📧 [SEND-EMAIL] Creating GeneratedDocument record for dashboard statistics...");
            await CreateGeneratedDocumentRecordAsync(tabId, request, emailJob, savedEmailJob.Id, userId);
            _logger.LogInformation("📧 [SEND-EMAIL] ✅ GeneratedDocument creation completed");

            // Send real-time notification
            var realTimeService = _serviceProvider.GetRequiredService<IRealTimeService>();
            await realTimeService.NotifyEmailStatusUpdateAsync(userId, new EmailStatusUpdate
            {
                EmailJobId = savedEmailJob.Id,
                LetterTypeDefinitionId = Guid.Parse(tabId),
                Status = "sent",
                Timestamp = DateTime.UtcNow,
                SendGridMessageId = sendGridMessageId,
                EmployeeName = employeeName,
                EmployeeEmail = employeeEmail
            });

            _logger.LogInformation("✅ [SEND-EMAIL] Email sent successfully for tab: {TabId}, employee: {EmployeeId}", tabId, request.EmployeeId);
            return Ok(ApiResponse<EmailJobDto>.SuccessResult(savedEmailJob));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [SEND-EMAIL] Error sending email for tab: {TabId}", tabId);
            return StatusCode(500, ApiResponse<EmailJobDto>.ErrorResult("An error occurred while sending email"));
        }
    }

    private async Task<string?> SendEmailDirectlyAsync(string subject, string content, string toEmail, string toName, string attachmentsJson, string? ccEmails = null)
    {
        try
        {
            var apiKey = _configuration["SendGrid:ApiKey"];
            if (string.IsNullOrEmpty(apiKey))
            {
                _logger.LogError("SendGrid API key not configured");
                return null;
            }

            var client = new SendGridClient(apiKey);
            
            // Get sender info from configuration
            var fromEmail = _configuration["SendGrid:FromEmail"] ?? "noreply@dochub.com";
            var fromName = _configuration["SendGrid:FromName"] ?? "DocHub System";
            var from = new EmailAddress(fromEmail, fromName);
            var to = new EmailAddress(toEmail, toName);
            
            // Check if content is HTML or plain text
            var isHtml = content.Contains("<") && content.Contains(">");
            var htmlContent = isHtml ? content : ConvertPlainTextToHtml(content);
            var plainTextContent = isHtml ? StripHtml(content) : content;
            
            var message = MailHelper.CreateSingleEmail(from, to, subject, plainTextContent, htmlContent);
            
            // Add CC if provided
            if (!string.IsNullOrEmpty(ccEmails))
            {
                var ccList = ccEmails.Split(',', StringSplitOptions.RemoveEmptyEntries);
                foreach (var cc in ccList)
                {
                    message.AddCc(new EmailAddress(cc.Trim()));
                }
            }

            // Add attachments if any
            if (!string.IsNullOrEmpty(attachmentsJson))
            {
                var attachments = JsonSerializer.Deserialize<List<EmailAttachmentRequest>>(attachmentsJson);
                if (attachments != null)
                {
                    foreach (var attachment in attachments)
                    {
                        var bytes = Convert.FromBase64String(attachment.Content);
                        message.AddAttachment(attachment.FileName, Convert.ToBase64String(bytes), attachment.MimeType);
                    }
                }
            }

            var response = await client.SendEmailAsync(message);
            
            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("Email sent successfully to {Email} with status {StatusCode}", toEmail, response.StatusCode);
                return response.Headers.GetValues("X-Message-Id").FirstOrDefault();
            }
            else
            {
                _logger.LogError("Failed to send email to {Email}. Status: {StatusCode}, Body: {Body}", 
                    toEmail, response.StatusCode, await response.Body.ReadAsStringAsync());
                return null;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending email to {Email}", toEmail);
            return null;
        }
    }

    private string GetCurrentUserId()
    {
        return User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? 
               User.FindFirst("sub")?.Value ?? 
               User.FindFirst("nameid")?.Value ?? 
               throw new UnauthorizedAccessException("User ID not found in token");
    }

    private async Task CreateGeneratedDocumentRecordAsync(string tabId, SendEmailWithPdfRequest request, EmailJob emailJob, Guid emailJobId, string userId)
    {
        try
        {
            _logger.LogInformation("📄 [GENERATED-DOCUMENT] ===== STARTING GeneratedDocument Creation =====");
            _logger.LogInformation("📄 [GENERATED-DOCUMENT] TabId: {TabId}", tabId);
            _logger.LogInformation("📄 [GENERATED-DOCUMENT] EmailJobId: {EmailJobId}", emailJobId);
            _logger.LogInformation("📄 [GENERATED-DOCUMENT] UserId: {UserId}", userId);
            _logger.LogInformation("📄 [GENERATED-DOCUMENT] EmployeeId: {EmployeeId}", request.EmployeeId);
            _logger.LogInformation("📄 [GENERATED-DOCUMENT] TemplateId: {TemplateId}", request.TemplateId);

            // Get required services
            _logger.LogInformation("📄 [GENERATED-DOCUMENT] Getting required services...");
            var generatedDocumentRepository = _serviceProvider.GetRequiredService<IGeneratedDocumentRepository>();
            var fileReferenceRepository = _serviceProvider.GetRequiredService<IFileReferenceRepository>();
            var letterTypeRepository = _serviceProvider.GetRequiredService<ILetterTypeDefinitionRepository>();
            _logger.LogInformation("📄 [GENERATED-DOCUMENT] ✅ All services obtained successfully");

            // Get letter type definition
            _logger.LogInformation("📄 [GENERATED-DOCUMENT] Looking up letter type for tab: {TabId}", tabId);
            var letterType = await letterTypeRepository.GetByIdAsync(Guid.Parse(tabId));
            if (letterType == null)
            {
                _logger.LogWarning("⚠️ [GENERATED-DOCUMENT] Letter type not found for tab: {TabId}", tabId);
                return;
            }
            _logger.LogInformation("📄 [GENERATED-DOCUMENT] ✅ Letter type found: {LetterTypeName}", letterType.DisplayName);

            // Create file reference for the email attachment (if PDF was generated)
            Guid? fileId = null;
            _logger.LogInformation("📄 [GENERATED-DOCUMENT] Checking for attachments in email job...");
            if (!string.IsNullOrEmpty(emailJob.Attachments))
            {
                _logger.LogInformation("📄 [GENERATED-DOCUMENT] ✅ Email job has attachments, processing...");
                try
                {
                    var attachments = JsonSerializer.Deserialize<EmailAttachmentRequest[]>(emailJob.Attachments);
                    var pdfAttachment = attachments?.FirstOrDefault(a => a.MimeType == "application/pdf");
                    _logger.LogInformation("📄 [GENERATED-DOCUMENT] Found {AttachmentCount} attachments, PDF attachment: {HasPdf}", 
                        attachments?.Length ?? 0, pdfAttachment != null);
                    
                    if (pdfAttachment != null && !string.IsNullOrEmpty(pdfAttachment.Content))
                    {
                        _logger.LogInformation("📄 [GENERATED-DOCUMENT] ✅ Processing PDF attachment: {FileName}", pdfAttachment.FileName);
                        var fileName = pdfAttachment.FileName;
                        var filePath = System.IO.Path.Combine("uploads", "generated", tabId, $"{emailJobId}_{fileName}");
                        
                        // Ensure directory exists
                        var directory = System.IO.Path.GetDirectoryName(filePath);
                        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                        {
                            Directory.CreateDirectory(directory);
                        }

                        // Decode and save the PDF
                        var pdfBytes = Convert.FromBase64String(pdfAttachment.Content);
                        await System.IO.File.WriteAllBytesAsync(filePath, pdfBytes);

                        // Create file reference
                        var fileReference = new FileReference
                        {
                            Id = Guid.NewGuid(),
                            FileName = fileName,
                            FilePath = filePath,
                            FileSize = pdfBytes.Length,
                            MimeType = "application/pdf",
                            Category = "document",
                            SubCategory = "generated",
                            UploadedBy = Guid.Parse(userId),
                            UploadedAt = DateTime.UtcNow
                        };

                        await fileReferenceRepository.AddAsync(fileReference);
                        fileId = fileReference.Id;
                        _logger.LogInformation("✅ [GENERATED-DOCUMENT] Created file reference: {FileId}", fileId);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "⚠️ [GENERATED-DOCUMENT] Failed to process email attachments for GeneratedDocument");
                }
            }

            // Create metadata
            var metadata = new Dictionary<string, object>
            {
                ["EmployeeId"] = request.EmployeeId,
                ["EmployeeName"] = emailJob.RecipientName ?? "Unknown",
                ["EmployeeEmail"] = emailJob.RecipientEmail ?? "Unknown",
                ["TemplateId"] = request.TemplateId,
                ["GeneratedAt"] = DateTime.UtcNow.ToString("O"),
                ["TabId"] = tabId,
                ["TabName"] = letterType.DisplayName,
                ["EmailJobId"] = emailJobId.ToString(),
                ["Subject"] = emailJob.Subject,
                ["Source"] = "EmailController"
            };

            if (request.EmployeeData != null)
            {
                metadata["EmployeeData"] = request.EmployeeData;
            }

                // Create generated document record
                _logger.LogInformation("📄 [GENERATED-DOCUMENT] Creating GeneratedDocument entity...");
                var generatedDocument = new GeneratedDocument
                {
                    Id = Guid.NewGuid(),
                    LetterTypeDefinitionId = Guid.Parse(tabId),
                    TemplateId = Guid.Parse(request.TemplateId),
                    FileId = fileId ?? Guid.Empty, // Use empty GUID if no file
                    GeneratedBy = Guid.Parse(userId),
                    CreatedBy = Guid.Parse(userId),
                    EmailJobId = emailJobId,
                    FileName = fileId.HasValue ? $"Email_Document_{emailJobId}.pdf" : null,
                    GeneratedAt = DateTime.UtcNow,
                    CreatedAt = DateTime.UtcNow,
                    Metadata = JsonSerializer.Serialize(metadata)
                };
                _logger.LogInformation("📄 [GENERATED-DOCUMENT] ✅ GeneratedDocument entity created with ID: {DocumentId}", generatedDocument.Id);

                _logger.LogInformation("📄 [GENERATED-DOCUMENT] Saving GeneratedDocument to database...");
                await generatedDocumentRepository.AddAsync(generatedDocument);
                _logger.LogInformation("📄 [GENERATED-DOCUMENT] ✅ GeneratedDocument saved to database");

                // Update the EmailJob to reference the GeneratedDocument
                _logger.LogInformation("📧 [GENERATED-DOCUMENT] Updating EmailJob to reference GeneratedDocument...");
                var emailJobRepository = _serviceProvider.GetRequiredService<IEmailJobRepository>();
                var emailJobToUpdate = await emailJobRepository.GetByIdAsync(emailJobId);
                if (emailJobToUpdate != null)
                {
                    emailJobToUpdate.DocumentId = generatedDocument.Id;
                    await emailJobRepository.UpdateAsync(emailJobToUpdate);
                    _logger.LogInformation("📧 [GENERATED-DOCUMENT] ✅ EmailJob updated with DocumentId: {DocumentId}", generatedDocument.Id);
                }

                _logger.LogInformation("✅ [GENERATED-DOCUMENT] ===== COMPLETED GeneratedDocument Creation =====");
                _logger.LogInformation("✅ [GENERATED-DOCUMENT] Successfully created GeneratedDocument record: {DocumentId} for email job: {EmailJobId}", 
                    generatedDocument.Id, emailJobId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [GENERATED-DOCUMENT] Error creating GeneratedDocument record for email job: {EmailJobId}", emailJobId);
            // Don't throw - this shouldn't break the email sending process
        }
    }

    private string ConvertPlainTextToHtml(string input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;
        
        // If input already contains HTML tags, return as-is
        if (input.Contains("<") && input.Contains(">"))
        {
            return input;
        }
        
        // Convert plain text to HTML
        return input
            .Replace("&", "&amp;")      // Escape ampersands first
            .Replace("<", "&lt;")       // Escape less-than
            .Replace(">", "&gt;")       // Escape greater-than
            .Replace("\r\n", "<br>")    // Convert Windows line breaks
            .Replace("\n", "<br>")      // Convert Unix line breaks
            .Replace("\r", "<br>");     // Convert Mac line breaks
    }

    private string StripHtml(string input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;
        
        // Simple HTML stripping - remove HTML tags
        var result = System.Text.RegularExpressions.Regex.Replace(input, "<.*?>", string.Empty);
        
        // Decode common HTML entities
        result = result
            .Replace("&amp;", "&")
            .Replace("&lt;", "<")
            .Replace("&gt;", ">")
            .Replace("&quot;", "\"")
            .Replace("&#39;", "'")
            .Replace("&nbsp;", " ");
            
        return result.Trim();
    }

    private async Task<byte[]?> GeneratePdfLetterAsync(string tabId, string templateId, string? signaturePath, Dictionary<string, object>? employeeData)
    {
        try
        {
            // Create a request similar to the preview generation
            var previewRequest = new GeneratePreviewRequest
            {
                TabDto = new DynamicTabDto
                {
                    Id = tabId,
                    Name = "Experience Letter",
                    DisplayName = "Experience Letter",
                    Description = "Experience Letter Tab",
                    Fields = new List<DynamicTabFieldDto>(),
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    DataSource = "excel",
                    HasData = true,
                    RecordCount = 1
                },
                Template = new DocumentTemplateDto
                {
                    Id = templateId,
                    FileId = templateId, // Assuming template ID is same as file ID
                    Name = "Experience Letter Template",
                    Type = "Experience Letter",
                    Placeholders = "EMP ID,EMP NAME,EMAIL,CLIENT,DOJ,LWD,DESIGNATION,CTC",
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                },
                Employee = new EmployeeDto
                {
                    Id = Guid.NewGuid().ToString(),
                    EmployeeId = GetEmployeeDataValue(employeeData, "empid", "employeeid", "emp_id", "EMP ID", "EmpID") ?? "",
                    Name = GetEmployeeDataValue(employeeData, "empname", "name", "full_name", "EMP NAME", "EmpName") ?? "",
                    FirstName = GetEmployeeDataValue(employeeData, "empname", "name", "first_name", "firstName")?.Split(' ')[0] ?? "",
                    LastName = GetEmployeeDataValue(employeeData, "empname", "name", "last_name", "lastName")?.Split(' ').Skip(1).FirstOrDefault() ?? "",
                    Email = GetEmployeeDataValue(employeeData, "email", "email_address", "EMAIL") ?? "",
                    Phone = GetEmployeeDataValue(employeeData, "phone", "mobile", "contact") ?? "",
                    Department = "ER",
                    Position = GetEmployeeDataValue(employeeData, "designation", "position", "role", "DESIGNATION") ?? "",
                    HireDate = ParseDate(GetEmployeeDataValue(employeeData, "doj", "joining_date", "hire_date", "DOJ")),
                    IsActive = true,
                    DynamicFields = employeeData ?? new Dictionary<string, object>()
                },
                SignaturePath = signaturePath,
                EmployeeData = CreateComprehensiveEmployeeData(employeeData)
            };

            // Call the document controller's generate preview method
            var documentController = new DocumentController(
                _serviceProvider.GetRequiredService<IDynamicLetterGenerationService>(),
                _serviceProvider.GetRequiredService<ILogger<DocumentController>>()
            );

            var result = await documentController.GeneratePreview(tabId, previewRequest);
            
            if (result is FileContentResult fileResult)
            {
                return fileResult.FileContents;
            }

            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating PDF letter for tab {TabId}", tabId);
            return null;
        }
    }

    private DateTime? ParseDate(string? dateString)
    {
        if (string.IsNullOrEmpty(dateString)) return null;
        
        if (DateTime.TryParse(dateString, out var date))
        {
            return date;
        }
        
        // Try common date formats
        var formats = new[] { "dd/MM/yyyy", "MM/dd/yyyy", "yyyy-MM-dd", "dd-MM-yyyy" };
        foreach (var format in formats)
        {
            if (DateTime.TryParseExact(dateString, format, null, System.Globalization.DateTimeStyles.None, out var parsedDate))
            {
                return parsedDate;
            }
        }
        
        return null;
    }

    private async Task<byte[]?> DownloadExistingPdfAsync(string pdfUrl)
    {
        try
        {
            _logger.LogInformation("📥 [DOWNLOAD-PDF] Downloading existing PDF from URL: {PdfUrl}", pdfUrl);
            
            using var httpClient = new HttpClient();
            var response = await httpClient.GetAsync(pdfUrl);
            
            if (response.IsSuccessStatusCode)
            {
                var pdfBytes = await response.Content.ReadAsByteArrayAsync();
                _logger.LogInformation("✅ [DOWNLOAD-PDF] Successfully downloaded PDF, size: {Size} bytes", pdfBytes.Length);
                return pdfBytes;
            }
            else
            {
                _logger.LogWarning("⚠️ [DOWNLOAD-PDF] Failed to download PDF from URL: {PdfUrl}, Status: {StatusCode}", 
                    pdfUrl, response.StatusCode);
                return null;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [DOWNLOAD-PDF] Error downloading PDF from URL: {PdfUrl}", pdfUrl);
            return null;
        }
    }

    private string? GetEmployeeDataValue(Dictionary<string, object>? employeeData, params string[] fieldNames)
    {
        if (employeeData == null) return null;
        
        foreach (var fieldName in fieldNames)
        {
            if (employeeData.TryGetValue(fieldName, out var value) && value != null)
            {
                return value.ToString();
            }
        }
        
        return null;
    }

    private Dictionary<string, object> CreateComprehensiveEmployeeData(Dictionary<string, object>? employeeData)
    {
        var comprehensiveData = new Dictionary<string, object>();
        
        if (employeeData == null) return comprehensiveData;
        
        // Copy all original data
        foreach (var kvp in employeeData)
        {
            comprehensiveData[kvp.Key] = kvp.Value ?? "";
        }
        
        // Add comprehensive mappings for common template placeholders
        var empId = GetEmployeeDataValue(employeeData, "empid", "employeeid", "emp_id", "EMP ID", "EmpID", "EmployeeId") ?? "";
        var empName = GetEmployeeDataValue(employeeData, "empname", "name", "full_name", "EMP NAME", "EmpName", "EmployeeName") ?? "";
        var email = GetEmployeeDataValue(employeeData, "email", "email_address", "EMAIL") ?? "";
        var client = GetEmployeeDataValue(employeeData, "client", "CLIENT", "Client") ?? "";
        var doj = GetEmployeeDataValue(employeeData, "doj", "joining_date", "hire_date", "DOJ", "DoJ") ?? "";
        var lwd = GetEmployeeDataValue(employeeData, "lwd", "last_working_day", "LWD", "LwD") ?? "";
        var designation = GetEmployeeDataValue(employeeData, "designation", "position", "role", "DESIGNATION", "Designation") ?? "";
        var ctc = GetEmployeeDataValue(employeeData, "ctc", "salary", "CTC", "Ctc") ?? "";
        
        // Add all possible variations of field names that might be used in templates
        var fieldMappings = new Dictionary<string, string>
        {
            // Employee ID variations
            { "EMP ID", empId },
            { "EmpID", empId },
            { "EmployeeId", empId },
            { "Employee_ID", empId },
            { "empid", empId },
            { "emp_id", empId },
            { "employeeid", empId },
            
            // Employee Name variations
            { "EMP NAME", empName },
            { "EmpName", empName },
            { "EmployeeName", empName },
            { "Employee_Name", empName },
            { "empname", empName },
            { "emp_name", empName },
            { "fullname", empName },
            { "full_name", empName },
            
            // Email variations
            { "EMAIL", email },
            { "Email", email },
            { "email", email },
            { "email_address", email },
            
            // Client variations
            { "CLIENT", client },
            { "Client", client },
            { "client", client },
            
            // Date of Joining variations
            { "DOJ", doj },
            { "DoJ", doj },
            { "doj", doj },
            { "joining_date", doj },
            { "hire_date", doj },
            
            // Last Working Day variations
            { "LWD", lwd },
            { "LwD", lwd },
            { "lwd", lwd },
            { "last_working_day", lwd },
            
            // Designation variations
            { "DESIGNATION", designation },
            { "Designation", designation },
            { "designation", designation },
            { "position", designation },
            { "role", designation },
            
            // CTC variations
            { "CTC", ctc },
            { "Ctc", ctc },
            { "ctc", ctc },
            { "salary", ctc },
            { "compensation", ctc }
        };
        
        // Add all mappings to the comprehensive data
        foreach (var mapping in fieldMappings)
        {
            if (!comprehensiveData.ContainsKey(mapping.Key))
            {
                comprehensiveData[mapping.Key] = mapping.Value;
            }
        }
        
        return comprehensiveData;
    }
}

public class SendEmailWithPdfRequest
{
    [JsonPropertyName("employeeId")]
    public string EmployeeId { get; set; } = string.Empty;
    
    [JsonPropertyName("templateId")]
    public string TemplateId { get; set; } = string.Empty;
    
    [JsonPropertyName("signaturePath")]
    public string? SignaturePath { get; set; }
    
    [JsonPropertyName("existingPdfUrl")]
    public string? ExistingPdfUrl { get; set; }
    
    [JsonPropertyName("existingPdfBase64")]
    public string? ExistingPdfBase64 { get; set; }
    
    [JsonPropertyName("subject")]
    public string Subject { get; set; } = string.Empty;
    
    [JsonPropertyName("content")]
    public string Content { get; set; } = string.Empty;
    
    [JsonPropertyName("cc")]
    public string? Cc { get; set; }
    
    [JsonPropertyName("employeeData")]
    public Dictionary<string, object>? EmployeeData { get; set; }
    
    [JsonPropertyName("extraAttachments")]
    public List<EmailAttachmentRequest>? ExtraAttachments { get; set; }
}

public class EmailAttachmentRequest
{
    [JsonPropertyName("fileName")]
    public string FileName { get; set; } = string.Empty;
    
    [JsonPropertyName("mimeType")]
    public string MimeType { get; set; } = string.Empty;
    
    [JsonPropertyName("content")]
    public string Content { get; set; } = string.Empty;
}