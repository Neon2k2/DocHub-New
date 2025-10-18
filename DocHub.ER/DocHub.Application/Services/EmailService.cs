using DocHub.Core.Entities;
using DocHub.Core.Interfaces;
using DocHub.Core.Interfaces.Repositories;
using DocHub.Shared.DTOs.Emails;
using DocHub.Shared.DTOs.Common;
using DocHub.Infrastructure.Data;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System.Text;
using System.Data.SqlClient;

namespace DocHub.Application.Services;

public class EmailService : IEmailService
{
    private readonly IEmailJobRepository _emailJobRepository;
    private readonly ILetterTypeDefinitionRepository _letterTypeRepository;
    private readonly IGeneratedDocumentRepository _documentRepository;
    private readonly ITableSchemaRepository _tableSchemaRepository;
    private readonly IExcelUploadRepository _excelUploadRepository;
    private readonly IEmailTemplateRepository _emailTemplateRepository;
    private readonly IFileManagementService _fileManagementService;
    private readonly IRealTimeService _realTimeService;
    private readonly IDynamicTableService _dynamicTableService;
    private readonly ILogger<EmailService> _logger;
    private readonly ILoggerFactory _loggerFactory;
    private readonly IConfiguration _configuration;
    private readonly DocHubDbContext _context;
    private readonly ICacheService _cacheService;

    public EmailService(
        IEmailJobRepository emailJobRepository,
        ILetterTypeDefinitionRepository letterTypeRepository,
        IGeneratedDocumentRepository documentRepository,
        ITableSchemaRepository tableSchemaRepository,
        IExcelUploadRepository excelUploadRepository,
        IEmailTemplateRepository emailTemplateRepository,
        IFileManagementService fileManagementService,
        IRealTimeService realTimeService,
        IDynamicTableService dynamicTableService,
        ILogger<EmailService> logger,
        ILoggerFactory loggerFactory,
        IConfiguration configuration,
        DocHubDbContext context,
        ICacheService cacheService)
    {
        _emailJobRepository = emailJobRepository;
        _letterTypeRepository = letterTypeRepository;
        _documentRepository = documentRepository;
        _tableSchemaRepository = tableSchemaRepository;
        _excelUploadRepository = excelUploadRepository;
        _emailTemplateRepository = emailTemplateRepository;
        _fileManagementService = fileManagementService;
        _realTimeService = realTimeService;
        _dynamicTableService = dynamicTableService;
        _logger = logger;
        _loggerFactory = loggerFactory;
        _configuration = configuration;
        _context = context;
        _cacheService = cacheService;
    }



    public async Task<IEnumerable<EmailJobDto>> GetEmailsAsync(string userId, bool isAdmin = false)
    {
        try
        {
            var emailJobs = await _emailJobRepository.GetIncludingAsync(
                e => isAdmin || e.SentBy == Guid.Parse(userId),
                e => e.LetterTypeDefinition!,
                e => e.ExcelUpload!,
                e => e.Document!,
                e => e.SentByUser!
            );

            var result = new List<EmailJobDto>();
            foreach (var job in emailJobs)
            {
                result.Add(await MapToEmailJobDtoAsync(job));
            }
            _logger.LogInformation("Retrieved {Count} email jobs for user {UserId} (admin: {IsAdmin})", 
                result.Count, userId, isAdmin);

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting emails");
            throw;
        }
    }

    public async Task<EmailJobDto> GetEmailByIdAsync(Guid jobId, string userId, bool isAdmin = false)
    {
        try
        {
            var emailJob = await _emailJobRepository.GetFirstIncludingAsync(
                e => e.Id == jobId && (isAdmin || e.SentBy == Guid.Parse(userId)),
                e => e.LetterTypeDefinition!,
                e => e.ExcelUpload!,
                e => e.Document!,
                e => e.SentByUser!
            );

            if (emailJob == null)
            {
                throw new ArgumentException("Email job not found");
            }

            return await MapToEmailJobDtoAsync(emailJob);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting email by ID");
            throw;
        }
    }

    public async Task<IEnumerable<EmailJobDto>> GetFailedEmailsAsync(string userId, bool isAdmin = false)
    {
        try
        {
            var failedJobs = await _emailJobRepository.GetIncludingAsync(
                e => (isAdmin || e.SentBy == Guid.Parse(userId)) && 
                     (e.Status == "bounced" || e.Status == "dropped" || !string.IsNullOrEmpty(e.ErrorMessage)),
                e => e.LetterTypeDefinition!,
                e => e.ExcelUpload!,
                e => e.Document!,
                e => e.SentByUser!
            );

            var result = new List<EmailJobDto>();
            foreach (var job in failedJobs)
            {
                result.Add(await MapToEmailJobDtoAsync(job));
            }
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting failed emails");
            throw;
        }
    }

    public async Task ProcessEmailJobAsync(Guid jobId)
    {
        try
        {
            var emailJob = await _emailJobRepository.GetFirstIncludingAsync(
                e => e.Id == jobId,
                e => e.LetterTypeDefinition!,
                e => e.ExcelUpload!,
                e => e.Document!,
                e => e.SentByUser!
            );

            if (emailJob == null)
            {
                _logger.LogWarning("Email job {JobId} not found", jobId);
                return;
            }

            // Extract recipient email and name from dynamic table if not provided
            string toEmail = emailJob.RecipientEmail ?? string.Empty;
            string? toName = emailJob.RecipientName;

            if (string.IsNullOrEmpty(toEmail))
    {
        try
        {
                    // Get data from dynamic table (only if ExcelUpload exists)
                    if (emailJob.ExcelUpload != null)
                    {
                        var tableName = GetTableNameFromExcelUpload(emailJob.ExcelUpload);
                        var tableData = await _dynamicTableService.GetDataFromDynamicTableAsync(tableName, 0, 1);
                    
                    if (tableData.Any())
                    {
                        var dataDict = tableData.First();
                        // Try common email field names
                        var emailFields = new[] { "email", "Email", "email_address", "EmailAddress", "recipient_email" };
                        foreach (var fieldName in emailFields)
                        {
                            if (dataDict.TryGetValue(fieldName, out var emailValue) && !string.IsNullOrEmpty(emailValue?.ToString()))
                            {
                                toEmail = emailValue.ToString()!;
                                break;
                            }
                        }

                        // Try common name field names
                        if (string.IsNullOrEmpty(toName))
                        {
                            var nameFields = new[] { "name", "Name", "full_name", "FullName", "recipient_name", "first_name", "last_name" };
                            var nameValues = new List<string>();
                            
                            foreach (var fieldName in nameFields)
                            {
                                if (dataDict.TryGetValue(fieldName, out var nameValue) && !string.IsNullOrEmpty(nameValue?.ToString()))
                                {
                                    nameValues.Add(nameValue.ToString()!);
                                }
                            }
                            
                            toName = string.Join(" ", nameValues).Trim();
                        }
                    }
                    }
        }
        catch (Exception ex)
        {
                    _logger.LogWarning(ex, "Error accessing dynamic table data for email job {EmailJobId}", emailJob.Id);
                }
            }

            if (string.IsNullOrEmpty(toEmail))
            {
                throw new ArgumentException("Recipient email address is required");
            }

            // Send email via SendGrid
            await SendEmailViaSendGridAsync(emailJob, toEmail, toName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing email job {JobId}", jobId);
            
            // Update job status to failed
            var emailJob = await _emailJobRepository.GetByIdAsync(jobId);
            if (emailJob != null)
            {
                emailJob.Status = "failed";
                emailJob.ErrorMessage = ex.Message;
                emailJob.UpdatedAt = DateTime.UtcNow;
                await _emailJobRepository.UpdateAsync(emailJob);

                // Send SignalR notification for failed status
                try
                {
                    var employeeInfo = await GetEmployeeInfoAsync(emailJob);
                    await _realTimeService.NotifyEmailStatusUpdateAsync(emailJob.SentBy.ToString(), new EmailStatusUpdate
                    {
                        EmailJobId = emailJob.Id,
                        Status = "failed",
                        Timestamp = DateTime.UtcNow,
                        Reason = ex.Message,
                        EmployeeName = employeeInfo.Name,
                        EmployeeEmail = employeeInfo.Email
                    });
                    
                    _logger.LogInformation("✅ [PROCESS_EMAIL] Sent SignalR notification for failed email job {EmailJobId}", emailJob.Id);
                }
                catch (Exception signalREx)
                {
                    _logger.LogError(signalREx, "❌ [PROCESS_EMAIL] Failed to send SignalR notification for failed email job {EmailJobId}: {Message}", 
                        emailJob.Id, signalREx.Message);
                }
            }
        }
    }

    private async Task SendEmailViaSendGridAsync(EmailJob emailJob, string toEmail, string? toName)
    {
        try
        {
            _logger.LogInformation("Sending email via SendGrid to {Email}", toEmail);

            // Get SendGrid configuration
            var apiKey = _configuration["SendGrid:ApiKey"];
            var fromEmail = _configuration["SendGrid:FromEmail"];
            var fromName = _configuration["SendGrid:FromName"];

            if (string.IsNullOrEmpty(apiKey))
            {
                throw new InvalidOperationException("SendGrid API key is not configured");
            }

            // Create SendGrid client
            var client = new SendGrid.SendGridClient(apiKey);

            // Parse attachments if any
            var attachments = new List<SendGrid.Helpers.Mail.Attachment>();
            if (!string.IsNullOrEmpty(emailJob.Attachments))
            {
                try
                {
                    var attachmentsList = JsonSerializer.Deserialize<List<Dictionary<string, object>>>(emailJob.Attachments);
                    if (attachmentsList != null)
                    {
                        foreach (var attachmentInfo in attachmentsList)
                        {
                            byte[]? fileBytes = null;
                            var fileName = attachmentInfo.GetValueOrDefault("fileName")?.ToString() ?? "attachment";
                            var mimeType = attachmentInfo.GetValueOrDefault("mimeType")?.ToString() ?? "application/octet-stream";
                            
                            // Try to get file by fileId first (preferred method)
                            if (attachmentInfo.TryGetValue("fileId", out var fileIdObj) && 
                                Guid.TryParse(fileIdObj.ToString(), out var fileId))
                            {
                                try
                                {
                                    var fileStream = await _fileManagementService.DownloadFileAsync(fileId);
                                    fileBytes = await ReadStreamAsync(fileStream);
                                    _logger.LogInformation("Successfully downloaded attachment {FileName} using fileId {FileId}", fileName, fileId);
                                }
                                catch (Exception ex)
                                {
                                    _logger.LogWarning(ex, "Failed to download file using fileId {FileId} for attachment {FileName}", fileId, fileName);
                                }
                            }
                            
                            // If fileId method failed, try to get file by fileUrl (fallback)
                            if (fileBytes == null && attachmentInfo.TryGetValue("fileUrl", out var fileUrlObj))
                            {
                                var fileUrl = fileUrlObj.ToString();
                                if (!string.IsNullOrEmpty(fileUrl) && Uri.TryCreate(fileUrl, UriKind.Absolute, out var uri))
                                {
                                    try
                                    {
                                        using var httpClient = new HttpClient();
                                        var httpResponse = await httpClient.GetAsync(uri);
                                        if (httpResponse.IsSuccessStatusCode)
                                        {
                                            fileBytes = await httpResponse.Content.ReadAsByteArrayAsync();
                                            _logger.LogInformation("Successfully downloaded attachment {FileName} using fileUrl {FileUrl}", fileName, fileUrl);
                                        }
                                    }
                                    catch (Exception ex)
                                    {
                                        _logger.LogWarning(ex, "Failed to download file using fileUrl {FileUrl} for attachment {FileName}", fileUrl, fileName);
                                    }
                                }
                            }
                            
                            // If we have file bytes, create the attachment
                            if (fileBytes != null && fileBytes.Length > 0)
                            {
                                var attachment = new SendGrid.Helpers.Mail.Attachment
                                {
                                    Content = Convert.ToBase64String(fileBytes),
                                    Filename = fileName,
                                    Type = mimeType,
                                    Disposition = "attachment"
                                };
                                
                                attachments.Add(attachment);
                                _logger.LogInformation("Added attachment {FileName} ({Size} bytes) to email", fileName, fileBytes.Length);
                            }
                            else
                            {
                                _logger.LogWarning("Could not retrieve file data for attachment {FileName}", fileName);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Error parsing email attachments for job {EmailJobId}", emailJob.Id);
                }
            }

            // Create SendGrid message
            var message = new SendGrid.Helpers.Mail.SendGridMessage()
            {
                From = new SendGrid.Helpers.Mail.EmailAddress(fromEmail, fromName),
                Subject = emailJob.Subject,
                PlainTextContent = StripHtml(emailJob.Content),
                HtmlContent = ConvertPlainTextToHtml(emailJob.Content)
            };

            message.AddTo(new SendGrid.Helpers.Mail.EmailAddress(toEmail, toName));

            // Add attachments
            if (attachments.Count > 0)
            {
                message.Attachments = attachments;
            }

            // Send email
            var response = await client.SendEmailAsync(message);

            if (response.IsSuccessStatusCode)
            {
                emailJob.Status = "sent";
                emailJob.SendGridMessageId = response.Headers.GetValues("X-Message-Id").FirstOrDefault();
                emailJob.SentAt = DateTime.UtcNow;
                emailJob.UpdatedAt = DateTime.UtcNow;
                
                await _emailJobRepository.UpdateAsync(emailJob);

                _logger.LogInformation("Email sent successfully to {Email} with message ID {MessageId}", 
                    toEmail, emailJob.SendGridMessageId);
            }
            else
            {
                throw new HttpRequestException($"SendGrid API returned status code: {response.StatusCode}");
            }

            // Send real-time notification
            var employeeInfo = await GetEmployeeInfoAsync(emailJob);
            await _realTimeService.NotifyEmailStatusUpdateAsync(emailJob.SentBy.ToString(), new EmailStatusUpdate
            {
                EmailJobId = emailJob.Id,
                Status = emailJob.Status,
                Timestamp = DateTime.UtcNow,
                SendGridMessageId = emailJob.SendGridMessageId,
                EmployeeName = employeeInfo.Name,
                EmployeeEmail = employeeInfo.Email
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending email via SendGrid for job {EmailJobId}", emailJob.Id);
            
            emailJob.Status = "failed";
            emailJob.ErrorMessage = ex.Message;
            emailJob.UpdatedAt = DateTime.UtcNow;
            
            await _emailJobRepository.UpdateAsync(emailJob);

            // Send failure notification
            var employeeInfo = await GetEmployeeInfoAsync(emailJob);
            await _realTimeService.NotifyEmailStatusUpdateAsync(emailJob.SentBy.ToString(), new EmailStatusUpdate
            {
                EmailJobId = emailJob.Id,
                Status = "failed",
                Timestamp = DateTime.UtcNow,
                Reason = ex.Message,
                EmployeeName = employeeInfo.Name,
                EmployeeEmail = employeeInfo.Email
            });
        }
    }

    private async Task<byte[]> ReadStreamAsync(Stream stream)
    {
        using var memoryStream = new MemoryStream();
        await stream.CopyToAsync(memoryStream);
        return memoryStream.ToArray();
    }

    private string StripHtml(string input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;
        
        return System.Text.RegularExpressions.Regex.Replace(input, "<.*?>", string.Empty);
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

    private async Task UpdateEmailStatusFromWebhookAsync(EmailJob emailJob, string? eventType, Dictionary<string, object> payload)
    {
        if (string.IsNullOrEmpty(eventType)) return;

        var timestamp = DateTime.UtcNow;
        if (payload.TryGetValue("timestamp", out var ts) && ts is long unixTime)
        {
            timestamp = DateTimeOffset.FromUnixTimeSeconds(unixTime).DateTime;
        }

        switch (eventType.ToLowerInvariant())
        {
            case "sent":
                emailJob.Status = "sent";
                emailJob.SentAt = timestamp;
                break;
            case "delivered":
                emailJob.Status = "delivered";
                emailJob.DeliveredAt = timestamp;
                break;
            case "opened":
                emailJob.Status = "opened";
                emailJob.OpenedAt = timestamp;
                break;
            case "clicked":
                emailJob.Status = "clicked";
                emailJob.ClickedAt = timestamp;
                break;
            case "bounced":
                emailJob.Status = "bounced";
                emailJob.BouncedAt = timestamp;
                if (payload.TryGetValue("reason", out var reason))
                {
                    emailJob.ErrorMessage = reason.ToString();
                }
                break;
            case "dropped":
                emailJob.Status = "dropped";
                emailJob.DroppedAt = timestamp;
                if (payload.TryGetValue("reason", out var dropReason))
                {
                    emailJob.ErrorMessage = dropReason.ToString();
                }
                break;
            case "unsubscribe":
                emailJob.Status = "unsubscribed";
                emailJob.UnsubscribedAt = timestamp;
                break;
        }

        emailJob.UpdatedAt = DateTime.UtcNow;
        await _emailJobRepository.UpdateAsync(emailJob);

        // Send SignalR notification for real-time status updates
        try
        {
            var employeeInfo = await GetEmployeeInfoAsync(emailJob);
            await _realTimeService.NotifyEmailStatusUpdateAsync(emailJob.SentBy.ToString(), new EmailStatusUpdate
            {
                EmailJobId = emailJob.Id,
                Status = emailJob.Status,
                Timestamp = DateTime.UtcNow,
                SendGridMessageId = emailJob.SendGridMessageId,
                EmployeeName = employeeInfo.Name,
                EmployeeEmail = employeeInfo.Email
            });
            
            _logger.LogInformation("✅ [WEBHOOK_STATUS] Sent SignalR notification for email job {EmailJobId} status update to {Status}", 
                emailJob.Id, emailJob.Status);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [WEBHOOK_STATUS] Failed to send SignalR notification for email job {EmailJobId}: {Message}", 
                emailJob.Id, ex.Message);
        }
    }

    private async Task<IEnumerable<EmailJobDto>> MapEmailJobsToDtoBatchAsync(IEnumerable<EmailJob> emailJobs)
    {
        try
        {
            _logger.LogInformation("🔄 [EMAIL-MAPPING] Starting batch mapping for {Count} email jobs", emailJobs.Count());
            
            var result = new List<EmailJobDto>();
            // Use the injected dynamic table service instead of creating a new one
            
            // Group email jobs by ExcelUploadId to batch dynamic table queries
            var jobsByExcelUpload = emailJobs
                .Where(job => job.ExcelUploadId.HasValue)
                .GroupBy(job => job.ExcelUploadId!.Value)
                .ToDictionary(g => g.Key, g => g.ToList());

            _logger.LogInformation("📊 [EMAIL-MAPPING] Grouped into {GroupCount} Excel upload groups", jobsByExcelUpload.Count);

            // Cache for dynamic table data to avoid repeated queries
            var dynamicTableDataCache = new Dictionary<Guid, List<Dictionary<string, object>>>();

            foreach (var emailJob in emailJobs)
            {
                try
                {
                    var dto = new EmailJobDto
                    {
                        Id = emailJob.Id,
                        LetterTypeDefinitionId = emailJob.LetterTypeDefinitionId,
                        LetterTypeName = emailJob.LetterTypeDefinition?.DisplayName ?? string.Empty,
                        ExcelUploadId = emailJob.ExcelUploadId,
                        DocumentId = emailJob.DocumentId,
                        DocumentName = emailJob.Document?.Template?.Name ?? string.Empty,
                        Subject = emailJob.Subject,
                        Content = emailJob.Content,
                        Attachments = emailJob.Attachments,
                        Status = emailJob.Status,
                        ErrorMessage = emailJob.ErrorMessage,
                        SendGridMessageId = emailJob.SendGridMessageId,
                        SentBy = emailJob.SentBy,
                        SentByName = $"{emailJob.SentByUser?.FirstName} {emailJob.SentByUser?.LastName}".Trim(),
                        SentAt = emailJob.SentAt,
                        CreatedAt = emailJob.CreatedAt,
                        UpdatedAt = emailJob.UpdatedAt,
                        RecipientEmail = emailJob.RecipientEmail,
                        RecipientName = emailJob.RecipientName,
                        SignatureId = emailJob.SignatureId,
                        SignatureName = emailJob.SignatureName,
                        UnsubscribedAt = emailJob.UnsubscribedAt,
                        BouncedAt = emailJob.BouncedAt,
                        DroppedAt = emailJob.DroppedAt,
                        DeliveredAt = emailJob.DeliveredAt,
                        OpenedAt = emailJob.OpenedAt,
                        ClickedAt = emailJob.ClickedAt,
                        ProcessedAt = emailJob.ProcessedAt
                    };

                    // Try to get employee info from dynamic table data if available
                    if (emailJob.ExcelUploadId.HasValue && emailJob.ExcelUpload != null)
                    {
                        try
                        {
                            // Check cache first
                            if (!dynamicTableDataCache.TryGetValue(emailJob.ExcelUploadId.Value, out var tableData))
                            {
                                var tableName = GetTableNameFromExcelUpload(emailJob.ExcelUpload);
                                tableData = await _dynamicTableService.GetDataFromDynamicTableAsync(tableName, 0, 1);
                                dynamicTableDataCache[emailJob.ExcelUploadId.Value] = tableData;
                            }

                            if (tableData.Any())
                            {
                                var dataDict = tableData.First();
                                ExtractEmployeeInfoFromData(dataDict, dto);
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "⚠️ [EMAIL-MAPPING] Error getting dynamic table data for email job {EmailJobId}", emailJob.Id);
                        }
                    }

                    result.Add(dto);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "❌ [EMAIL-MAPPING] Error mapping email job {EmailJobId}", emailJob.Id);
                    // Add a basic DTO even if mapping fails
                    result.Add(new EmailJobDto
                    {
                        Id = emailJob.Id,
                        LetterTypeDefinitionId = emailJob.LetterTypeDefinitionId,
                        LetterTypeName = emailJob.LetterTypeDefinition?.DisplayName ?? string.Empty,
                        ExcelUploadId = emailJob.ExcelUploadId,
                        DocumentId = emailJob.DocumentId,
                        Subject = emailJob.Subject,
                        Content = emailJob.Content,
                        Status = emailJob.Status,
                        ErrorMessage = emailJob.ErrorMessage,
                        SendGridMessageId = emailJob.SendGridMessageId,
                        SentBy = emailJob.SentBy,
                        SentByName = $"{emailJob.SentByUser?.FirstName} {emailJob.SentByUser?.LastName}".Trim(),
                        SentAt = emailJob.SentAt,
                        CreatedAt = emailJob.CreatedAt,
                        UpdatedAt = emailJob.UpdatedAt,
                        RecipientEmail = emailJob.RecipientEmail,
                        RecipientName = emailJob.RecipientName
                    });
                }
            }

            _logger.LogInformation("✅ [EMAIL-MAPPING] Successfully mapped {Count} email jobs", result.Count);
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [EMAIL-MAPPING] Error in batch mapping");
            throw;
        }
    }

    private void ExtractEmployeeInfoFromData(Dictionary<string, object> dataDict, EmailJobDto dto)
    {
        try
        {
            // Try common employee ID field names
            var idFields = new[] { "employee_id", "employeeId", "EmployeeId", "emp_id", "EmpId", "id", "Id" };
            foreach (var fieldName in idFields)
            {
                if (dataDict.TryGetValue(fieldName, out var idValue) && !string.IsNullOrEmpty(idValue?.ToString()))
                {
                    dto.EmployeeId = idValue.ToString()!;
                    break;
                }
            }

            // Try common name field names
            var nameFields = new[] { "name", "Name", "full_name", "FullName", "recipient_name", "first_name", "last_name" };
            var firstName = string.Empty;
            var lastName = string.Empty;
            
            foreach (var fieldName in nameFields)
            {
                if (dataDict.TryGetValue(fieldName, out var nameValue) && !string.IsNullOrEmpty(nameValue?.ToString()))
                {
                    dto.EmployeeName = nameValue.ToString()!;
                    break;
                }
            }

            // Try first_name and last_name separately
            if (string.IsNullOrEmpty(dto.EmployeeName))
            {
                if (dataDict.TryGetValue("first_name", out var firstNameValue) && !string.IsNullOrEmpty(firstNameValue?.ToString()))
                {
                    firstName = firstNameValue.ToString()!;
                }
                if (dataDict.TryGetValue("last_name", out var lastNameValue) && !string.IsNullOrEmpty(lastNameValue?.ToString()))
                {
                    lastName = lastNameValue.ToString()!;
                }
                if (!string.IsNullOrEmpty(firstName) || !string.IsNullOrEmpty(lastName))
                {
                    dto.EmployeeName = $"{firstName} {lastName}".Trim();
                }
            }

            // Try common email field names
            var emailFields = new[] { "email", "Email", "email_address", "EmailAddress", "recipient_email", "employee_email" };
            foreach (var fieldName in emailFields)
            {
                if (dataDict.TryGetValue(fieldName, out var emailValue) && !string.IsNullOrEmpty(emailValue?.ToString()))
                {
                    dto.EmployeeEmail = emailValue.ToString()!;
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "⚠️ [EMAIL-MAPPING] Error extracting employee info from data");
        }
    }

    private EmailJobSummaryDto MapToEmailJobSummaryDto(EmailJob emailJob)
    {
        // Parse attachments to get count
        var attachmentCount = 0;
        var hasAttachments = false;
        if (!string.IsNullOrEmpty(emailJob.Attachments))
        {
            try
            {
                var attachments = JsonSerializer.Deserialize<List<object>>(emailJob.Attachments);
                attachmentCount = attachments?.Count ?? 0;
                hasAttachments = attachmentCount > 0;
            }
            catch
            {
                // Ignore parsing errors
            }
        }

        // Create content preview (first 200 characters, strip HTML)
        var contentPreview = string.Empty;
        if (!string.IsNullOrEmpty(emailJob.Content))
        {
            // Strip HTML tags for preview
            contentPreview = System.Text.RegularExpressions.Regex.Replace(emailJob.Content, "<.*?>", string.Empty);
            contentPreview = contentPreview.Length > 200 ? contentPreview.Substring(0, 200) + "..." : contentPreview;
        }

        // Parse attachment details
        var attachmentDetails = new List<AttachmentDetail>();
        if (!string.IsNullOrEmpty(emailJob.Attachments))
        {
            try
            {
                var attachments = JsonSerializer.Deserialize<List<object>>(emailJob.Attachments);
                if (attachments != null)
                {
                    foreach (var attachment in attachments)
                    {
                        if (attachment is JsonElement element)
                        {
                            attachmentDetails.Add(new AttachmentDetail
                            {
                                FileName = element.TryGetProperty("fileName", out var fileName) ? fileName.GetString() ?? string.Empty : string.Empty,
                                MimeType = element.TryGetProperty("mimeType", out var mimeType) ? mimeType.GetString() ?? string.Empty : string.Empty,
                                Size = element.TryGetProperty("size", out var size) ? size.GetInt64() : 0
                            });
                        }
                    }
                }
            }
            catch
            {
                // Ignore parsing errors
            }
        }

        return new EmailJobSummaryDto
        {
            Id = emailJob.Id,
            LetterTypeDefinitionId = emailJob.LetterTypeDefinitionId,
            LetterTypeName = emailJob.LetterTypeDefinition?.DisplayName ?? string.Empty,
            ExcelUploadId = emailJob.ExcelUploadId,
            DocumentId = emailJob.DocumentId,
            DocumentName = emailJob.Document?.Template?.Name ?? string.Empty,
            TemplateId = emailJob.Document?.TemplateId,
            TemplateName = emailJob.Document?.Template?.Name ?? string.Empty,
            SignatureId = emailJob.SignatureId,
            SignatureName = emailJob.SignatureName ?? emailJob.Signature?.Name ?? string.Empty,
            Subject = emailJob.Subject,
            ContentPreview = contentPreview,
            HasAttachments = hasAttachments,
            AttachmentCount = attachmentCount,
            AttachmentDetails = attachmentDetails,
            Status = emailJob.Status,
            ErrorMessage = emailJob.ErrorMessage,
            SendGridMessageId = emailJob.SendGridMessageId,
            SentBy = emailJob.SentBy,
            SentByName = $"{emailJob.SentByUser?.FirstName} {emailJob.SentByUser?.LastName}".Trim(),
            SentAt = emailJob.SentAt,
            CreatedAt = emailJob.CreatedAt,
            UpdatedAt = emailJob.UpdatedAt,
            EmployeeId = string.Empty, // Not needed for summary
            EmployeeName = emailJob.RecipientName ?? string.Empty,
            EmployeeEmail = emailJob.RecipientEmail ?? string.Empty,
            RecipientEmail = emailJob.RecipientEmail,
            RecipientName = emailJob.RecipientName,
            UnsubscribedAt = emailJob.UnsubscribedAt,
            BouncedAt = emailJob.BouncedAt,
            DroppedAt = emailJob.DroppedAt,
            DeliveredAt = emailJob.DeliveredAt,
            OpenedAt = emailJob.OpenedAt,
            ClickedAt = emailJob.ClickedAt,
            ProcessedAt = emailJob.ProcessedAt,
            TrackingId = emailJob.TrackingId,
            RetryCount = emailJob.RetryCount,
            LastRetryAt = emailJob.LastRetryAt,
            BounceReason = emailJob.BounceReason,
            DropReason = emailJob.DropReason
        };
    }

    private async Task<EmailJobDto> MapToEmailJobDtoAsync(EmailJob emailJob)
    {
        // Extract employee information from dynamic table
        var employeeId = string.Empty;
        var employeeName = string.Empty;
        var employeeEmail = string.Empty;

        try
        {
            if (emailJob.ExcelUpload != null)
            {
                // Use the injected dynamic table service instead of creating a new one
                var tableName = GetTableNameFromExcelUpload(emailJob.ExcelUpload);
                var tableData = await _dynamicTableService.GetDataFromDynamicTableAsync(tableName, 0, 1);
            
            if (tableData.Any())
            {
                var dataDict = tableData.First();
                if (dataDict != null)
                {
                    // Try common employee ID field names
                    var idFields = new[] { "employee_id", "employeeId", "EmployeeId", "emp_id", "EmpId", "id", "Id" };
                    foreach (var fieldName in idFields)
                    {
                        if (dataDict.TryGetValue(fieldName, out var idValue) && !string.IsNullOrEmpty(idValue?.ToString()))
                        {
                            employeeId = idValue.ToString()!;
                            break;
                        }
                    }

                    // Try common name field names
                    var nameFields = new[] { "name", "Name", "full_name", "FullName", "recipient_name", "first_name", "last_name" };
                    var firstName = string.Empty;
                    var lastName = string.Empty;
                    
                    foreach (var fieldName in nameFields)
                    {
                        if (dataDict.TryGetValue(fieldName, out var nameValue) && !string.IsNullOrEmpty(nameValue?.ToString()))
                        {
                            employeeName = nameValue.ToString()!;
                            break;
                        }
                    }

                    // Try first_name and last_name separately
                    if (string.IsNullOrEmpty(employeeName))
                    {
                        if (dataDict.TryGetValue("first_name", out var firstNameValue) && !string.IsNullOrEmpty(firstNameValue?.ToString()))
                        {
                            firstName = firstNameValue.ToString()!;
                        }
                        if (dataDict.TryGetValue("last_name", out var lastNameValue) && !string.IsNullOrEmpty(lastNameValue?.ToString()))
                        {
                            lastName = lastNameValue.ToString()!;
                        }
                        if (!string.IsNullOrEmpty(firstName) || !string.IsNullOrEmpty(lastName))
                        {
                            employeeName = $"{firstName} {lastName}".Trim();
                        }
                    }

                    // Try common email field names
                    var emailFields = new[] { "email", "Email", "email_address", "EmailAddress", "recipient_email", "employee_email" };
                    foreach (var fieldName in emailFields)
                    {
                        if (dataDict.TryGetValue(fieldName, out var emailValue) && !string.IsNullOrEmpty(emailValue?.ToString()))
                        {
                            employeeEmail = emailValue.ToString()!;
                            break;
                        }
                        }
                    }
                }
            }
            }
            catch (Exception ex)
            {
            _logger.LogWarning(ex, "Error parsing dynamic table data for email job {EmailJobId}", emailJob.Id);
        }

        return new EmailJobDto
        {
            Id = emailJob.Id,
            LetterTypeDefinitionId = emailJob.LetterTypeDefinitionId,
            LetterTypeName = emailJob.LetterTypeDefinition?.DisplayName ?? string.Empty,
            ExcelUploadId = emailJob.ExcelUploadId,
            DocumentId = emailJob.DocumentId,
            DocumentName = emailJob.Document?.Template?.Name ?? string.Empty,
            Subject = emailJob.Subject,
            Content = emailJob.Content,
            Attachments = emailJob.Attachments,
            Status = emailJob.Status,
            ErrorMessage = emailJob.ErrorMessage,
            SendGridMessageId = emailJob.SendGridMessageId,
            SentBy = emailJob.SentBy,
            SentByName = $"{emailJob.SentByUser?.FirstName} {emailJob.SentByUser?.LastName}".Trim(),
            SentAt = emailJob.SentAt,
            CreatedAt = emailJob.CreatedAt,
            UpdatedAt = emailJob.UpdatedAt,
            EmployeeId = employeeId,
            EmployeeName = employeeName,
            EmployeeEmail = employeeEmail,
            RecipientEmail = emailJob.RecipientEmail,
            RecipientName = emailJob.RecipientName,
            UnsubscribedAt = emailJob.UnsubscribedAt,
            BouncedAt = emailJob.BouncedAt,
            DroppedAt = emailJob.DroppedAt,
            DeliveredAt = emailJob.DeliveredAt,
            OpenedAt = emailJob.OpenedAt,
            ClickedAt = emailJob.ClickedAt,
            ProcessedAt = emailJob.ProcessedAt
        };
    }

    private string GetTableNameFromExcelUpload(ExcelUpload excelUpload)
    {
        // Get the table name from the letter type definition's display name
        if (excelUpload.LetterTypeDefinition == null)
        {
            throw new InvalidOperationException("Excel upload has no associated letter type definition");
        }

        // Use the display name from the letter type definition as the base for table name
        var tabName = excelUpload.LetterTypeDefinition.DisplayName;
        if (string.IsNullOrEmpty(tabName))
        {
            throw new InvalidOperationException("Letter type definition has no display name");
        }

        // Clean the tab name to make it a valid table name
        var cleanTabName = System.Text.RegularExpressions.Regex.Replace(tabName, @"[^a-zA-Z0-9_]", "_");
        
        // If we have parsed data with a specific table name, use that
        if (!string.IsNullOrEmpty(excelUpload.ParsedData))
        {
            try
            {
                var parsedData = JsonSerializer.Deserialize<Dictionary<string, object>>(excelUpload.ParsedData);
                if (parsedData != null && parsedData.ContainsKey("TableName"))
                {
                    return parsedData["TableName"].ToString() ?? cleanTabName;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error parsing table name from Excel upload data, using tab name: {TabName}", cleanTabName);
            }
        }

        return cleanTabName;
    }


    // Additional interface methods

    public async Task<IEnumerable<EmailJobDto>> GetEmailJobsAsync(GetEmailJobsRequest request, string userId, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("📧 [EMAIL-JOBS] Getting email jobs for user {UserId} with page {Page}, pageSize {PageSize}", userId, request.Page, request.PageSize);
            
            // Validate user ID
            if (!Guid.TryParse(userId, out var userGuid))
            {
                _logger.LogWarning("⚠️ [EMAIL-JOBS] Invalid user ID format: {UserId}", userId);
                return new List<EmailJobDto>();
            }
            
            // Limit the page size to prevent large queries and timeouts (stricter cap)
            var pageSize = Math.Min(request.PageSize, 20);
            var skip = (request.Page - 1) * pageSize;

            // Create cache key based on request parameters and user ID
            var cacheKey = $"email_jobs:{userId}:{request.Page}:{pageSize}:{request.Status}:{request.FromDate?.ToString("yyyy-MM-dd")}:{request.ToDate?.ToString("yyyy-MM-dd")}";
            
            // Try to get from cache first
            var cachedResult = await _cacheService.GetAsync<IEnumerable<EmailJobDto>>(cacheKey);
            if (cachedResult != null)
            {
                _logger.LogDebug("📦 [EMAIL-JOBS] Cache hit for key: {CacheKey}", cacheKey);
                return cachedResult;
            }

            _logger.LogDebug("📦 [EMAIL-JOBS] Cache miss for key: {CacheKey}", cacheKey);

            // Determine admin role from database
            var isAdmin = await _context.UserRoles
                .Include(ur => ur.Role)
                .AnyAsync(ur => ur.UserId == userGuid && ur.Role.Name == "Admin", cancellationToken);

            // CRITICAL: Filter by user ID first to prevent querying all records (skip for admins)
            var emailJobsQuery = _emailJobRepository.GetQueryable().AsQueryable();
            if (!isAdmin)
            {
                emailJobsQuery = emailJobsQuery.Where(ej => ej.SentBy == userGuid);
            }
            
            // Apply additional filters at database level for better performance
            if (!string.IsNullOrEmpty(request.Status))
            {
                emailJobsQuery = emailJobsQuery.Where(e => e.Status == request.Status);
            }
            
            if (request.FromDate.HasValue)
            {
                emailJobsQuery = emailJobsQuery.Where(e => e.CreatedAt >= request.FromDate.Value);
            }
            
            if (request.ToDate.HasValue)
            {
                emailJobsQuery = emailJobsQuery.Where(e => e.CreatedAt <= request.ToDate.Value);
            }

            // Apply pagination and ordering with optimized query - single projection to DTO, minimal fields
            var result = await emailJobsQuery
                .OrderByDescending(ej => ej.CreatedAt)
                .Skip(skip)
                .Take(pageSize)
                .Select(ej => new EmailJobDto
                {
                    Id = ej.Id,
                    LetterTypeDefinitionId = ej.LetterTypeDefinitionId,
                    LetterTypeName = "", // defer name lookup to a separate lightweight call if needed
                    ExcelUploadId = ej.ExcelUploadId,
                    DocumentId = ej.DocumentId,
                    DocumentName = "Generated Document",
                    Subject = ej.Subject,
                    Content = "",
                    Attachments = ej.Attachments,
                    Status = ej.Status,
                    ErrorMessage = ej.ErrorMessage,
                    SendGridMessageId = ej.SendGridMessageId,
                    SentBy = ej.SentBy,
                    SentByName = "",
                    SentAt = ej.SentAt,
                    CreatedAt = ej.CreatedAt,
                    UpdatedAt = ej.UpdatedAt,
                    EmployeeId = ej.ExcelUploadId.HasValue ? ej.ExcelUploadId.ToString()! : "",
                    EmployeeName = ej.RecipientName ?? "",
                    EmployeeEmail = ej.RecipientEmail ?? "",
                    RecipientEmail = ej.RecipientEmail,
                    RecipientName = ej.RecipientName,
                    TrackingId = ej.TrackingId,
                    RetryCount = ej.RetryCount,
                    SignatureId = ej.SignatureId,
                    SignatureName = ej.SignatureName
                })
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            _logger.LogInformation("✅ [EMAIL-JOBS] Retrieved {Count} email jobs (DTO) for user {UserId}", result.Count, userId);
            
            // Cache the result for 5 minutes
            await _cacheService.SetAsync(cacheKey, result, TimeSpan.FromMinutes(5));
            
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [EMAIL-JOBS] Error getting email jobs for user {UserId}", userId);
            // Return empty list instead of throwing to prevent frontend crashes
            return new List<EmailJobDto>();
        }
    }


    public async Task<string> RenderEmailContentAsync(string content, object data)
    {
        try
        {
            _logger.LogDebug("🎨 [EMAIL_RENDER] Starting email content rendering");
            
            // Simple template rendering - replace placeholders with data
            var result = content;
            
            if (data != null)
            {
                var properties = data.GetType().GetProperties();
                foreach (var prop in properties)
                {
                    var placeholder = $"{{{prop.Name}}}";
                    var value = prop.GetValue(data)?.ToString() ?? string.Empty;
                    result = result.Replace(placeholder, value);
                }
            }

            _logger.LogDebug("✅ [EMAIL_RENDER] Email content rendering completed");
            return await Task.FromResult(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [EMAIL_RENDER] Error rendering email content");
            throw;
        }
    }



    public async Task ProcessEmailEventAsync(string eventType, object eventData)
    {
        _logger.LogInformation("📨 [EMAIL-SERVICE] Processing email event: {EventType}", eventType);
        try
        {
            _logger.LogInformation("Processing email event: {EventType}", eventType);
            
            // Convert event data to dictionary for processing
            var dataDict = new Dictionary<string, object>();
            if (eventData != null)
            {
                var properties = eventData.GetType().GetProperties();
                foreach (var prop in properties)
                {
                    dataDict[prop.Name] = prop.GetValue(eventData) ?? string.Empty;
                }
            }

            // Process based on event type
            switch (eventType.ToLowerInvariant())
            {
                case "sent":
                case "delivered":
                case "opened":
                case "clicked":
                case "bounced":
                case "dropped":
                case "unsubscribe":
                    if (dataDict.TryGetValue("email_job_id", out var jobIdObj) && 
                        Guid.TryParse(jobIdObj.ToString(), out var jobId))
                    {
                        var emailJob = await _emailJobRepository.GetByIdAsync(jobId);
                        if (emailJob != null)
                        {
                            await UpdateEmailStatusFromWebhookAsync(emailJob, eventType, dataDict);
                        }
                    }
                    break;
                default:
                    _logger.LogWarning("Unknown email event type: {EventType}", eventType);
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing email event");
            throw;
        }
    }



    public async Task PollEmailStatusesAsync()
    {
        try
        {
            _logger.LogDebug("🔍 [EMAIL_POLLING] Starting email status polling at {Timestamp}", DateTime.UtcNow);

            // Get emails that are sent but not yet delivered, opened, clicked, bounced, or dropped
            // Also include emails that are pending but have been sent for more than 30 seconds (in case status update failed)
            var thirtySecondsAgo = DateTime.UtcNow.AddSeconds(-30);
            // Use repository method - this should be optimized with a specific repository method
            var allEmailJobs = await _emailJobRepository.GetIncludingAsync();
            var emailsToCheck = allEmailJobs
                .Where(e => (e.Status == "sent" || (e.Status == "pending" && e.SentAt.HasValue && e.SentAt.Value < thirtySecondsAgo)) && 
                           e.SendGridMessageId != null && 
                           e.DeliveredAt == null && 
                           e.BouncedAt == null && 
                           e.DroppedAt == null)
                .Take(50) // Limit to 50 emails per polling cycle
                .ToList();

            _logger.LogDebug("📊 [EMAIL_POLLING] Found {Count} emails to check for status updates", emailsToCheck.Count);

            if (!emailsToCheck.Any())
            {
                _logger.LogDebug("✅ [EMAIL_POLLING] No emails to check for status updates");
                return;
            }

            _logger.LogInformation("🔄 [EMAIL_POLLING] Checking status for {Count} emails", emailsToCheck.Count);

            var successCount = 0;
            var errorCount = 0;

            foreach (var emailJob in emailsToCheck)
            {
                try
                {
                    _logger.LogDebug("📧 [EMAIL_POLLING] Checking status for email job {EmailJobId} (SendGrid ID: {SendGridId})", 
                        emailJob.Id, emailJob.SendGridMessageId);
                    
                    await CheckEmailStatusWithSendGridAsync(emailJob);
                    successCount++;
                    
                    _logger.LogDebug("✅ [EMAIL_POLLING] Successfully checked status for email job {EmailJobId}", emailJob.Id);
                }
                catch (Exception ex)
                {
                    errorCount++;
                    _logger.LogError(ex, "❌ [EMAIL_POLLING] Error checking status for email job {EmailJobId}: {Message}", 
                        emailJob.Id, ex.Message);
                }
            }

            _logger.LogInformation("📈 [EMAIL_POLLING] Polling completed - Success: {SuccessCount}, Errors: {ErrorCount}", 
                successCount, errorCount);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [EMAIL_POLLING] Error in email status polling: {Message}", ex.Message);
        }
    }

    private async Task CheckEmailStatusWithSendGridAsync(EmailJob emailJob)
    {
        try
        {
            _logger.LogDebug("🔍 [SENDGRID_CHECK] Starting SendGrid Activity API check for email job {EmailJobId}", emailJob.Id);
            
            var apiKey = _configuration["SendGrid:ApiKey"];
            if (string.IsNullOrEmpty(apiKey))
            {
                _logger.LogWarning("⚠️ [SENDGRID_CHECK] SendGrid API key not configured for email job {EmailJobId}", emailJob.Id);
                return;
            }

            _logger.LogDebug("🔑 [SENDGRID_CHECK] API key found, creating SendGrid client for email job {EmailJobId}", emailJob.Id);
            var client = new SendGrid.SendGridClient(apiKey);
            
            // Use SendGrid Activity API to get events for this message
            var queryParams = new Dictionary<string, string>
            {
                { "query", $"sg_message_id=\"{emailJob.SendGridMessageId}\"" },
                { "limit", "10" }
            };

            _logger.LogDebug("📡 [SENDGRID_CHECK] Making Activity API request to SendGrid for message {MessageId}", emailJob.SendGridMessageId);
            
            // Build query string manually
            var queryString = string.Join("&", queryParams.Select(kvp => $"{kvp.Key}={Uri.EscapeDataString(kvp.Value)}"));
            var fullUrl = $"messages?{queryString}";
            
            var response = await client.RequestAsync(
                method: SendGrid.SendGridClient.Method.GET,
                urlPath: fullUrl
            );

            _logger.LogDebug("📊 [SENDGRID_CHECK] SendGrid Activity API response status: {StatusCode} for message {MessageId}", 
                response.StatusCode, emailJob.SendGridMessageId);

            if (response.IsSuccessStatusCode)
            {
                var responseBody = await response.Body.ReadAsStringAsync();
                _logger.LogDebug("📄 [SENDGRID_CHECK] Activity API response body length: {Length} for message {MessageId}", 
                    responseBody.Length, emailJob.SendGridMessageId);
                
                // Log the actual response for debugging
                _logger.LogDebug("📄 [SENDGRID_CHECK] Activity API response body: {ResponseBody}", responseBody);
                
                var activityData = JsonSerializer.Deserialize<JsonElement>(responseBody);
                _logger.LogDebug("✅ [SENDGRID_CHECK] Successfully parsed SendGrid Activity API response for message {MessageId}", 
                    emailJob.SendGridMessageId);

                // Parse the response and update email status
                await UpdateEmailStatusFromActivityApiAsync(emailJob, activityData);
            }
            else
            {
                _logger.LogWarning("⚠️ [SENDGRID_CHECK] Failed to get message status from SendGrid Activity API for {MessageId}. Status: {StatusCode}", 
                    emailJob.SendGridMessageId, response.StatusCode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [SENDGRID_CHECK] Error checking SendGrid Activity API status for email job {EmailJobId}: {Message}", 
                emailJob.Id, ex.Message);
        }
    }

    private async Task UpdateEmailStatusFromActivityApiAsync(EmailJob emailJob, JsonElement activityData)
    {
        try
        {
            _logger.LogDebug("🔄 [STATUS_UPDATE] Starting Activity API status update for email job {EmailJobId} with current status {CurrentStatus}", 
                emailJob.Id, emailJob.Status);
            
            var hasUpdates = false;
            var oldStatus = emailJob.Status;

            // The Activity API returns an array of events
            if (activityData.TryGetProperty("messages", out var messages) && 
                messages.ValueKind == JsonValueKind.Array)
            {
                _logger.LogDebug("📋 [STATUS_UPDATE] Found {Count} messages in Activity API response for email job {EmailJobId}", 
                    messages.GetArrayLength(), emailJob.Id);

                foreach (var message in messages.EnumerateArray())
                {
                    if (message.TryGetProperty("events", out var events) && 
                        events.ValueKind == JsonValueKind.Array)
                    {
                        _logger.LogDebug("📊 [STATUS_UPDATE] Found {Count} events for message in email job {EmailJobId}", 
                            events.GetArrayLength(), emailJob.Id);

                        foreach (var eventItem in events.EnumerateArray())
                        {
                            if (eventItem.TryGetProperty("event", out var eventType))
                            {
                                var eventTypeStr = eventType.GetString();
                                _logger.LogDebug("🎯 [STATUS_UPDATE] Processing event type: {EventType} for email job {EmailJobId}", 
                                    eventTypeStr, emailJob.Id);

                                switch (eventTypeStr?.ToLowerInvariant())
                                {
                                    case "delivered":
                                        if (emailJob.DeliveredAt == null && 
                                            eventItem.TryGetProperty("timestamp", out var deliveredTimestamp))
                                        {
                                            emailJob.Status = "delivered";
                                            emailJob.DeliveredAt = DateTimeOffset.FromUnixTimeSeconds(deliveredTimestamp.GetInt64()).DateTime;
                                            hasUpdates = true;
                                            _logger.LogInformation("✅ [STATUS_UPDATE] Updated to delivered status for email job {EmailJobId}", emailJob.Id);
                                        }
                                        break;

                                    case "open":
                                        if (emailJob.OpenedAt == null && 
                                            eventItem.TryGetProperty("timestamp", out var openedTimestamp))
                                        {
                                            emailJob.Status = "opened";
                                            emailJob.OpenedAt = DateTimeOffset.FromUnixTimeSeconds(openedTimestamp.GetInt64()).DateTime;
                                            hasUpdates = true;
                                            _logger.LogInformation("✅ [STATUS_UPDATE] Updated to opened status for email job {EmailJobId}", emailJob.Id);
                                        }
                                        break;

                                    case "click":
                                        if (emailJob.ClickedAt == null && 
                                            eventItem.TryGetProperty("timestamp", out var clickedTimestamp))
                                        {
                                            emailJob.Status = "clicked";
                                            emailJob.ClickedAt = DateTimeOffset.FromUnixTimeSeconds(clickedTimestamp.GetInt64()).DateTime;
                                            hasUpdates = true;
                                            _logger.LogInformation("✅ [STATUS_UPDATE] Updated to clicked status for email job {EmailJobId}", emailJob.Id);
                                        }
                                        break;

                                    case "bounce":
                                        if (emailJob.BouncedAt == null && 
                                            eventItem.TryGetProperty("timestamp", out var bouncedTimestamp))
                                        {
                                            emailJob.Status = "bounced";
                                            emailJob.BouncedAt = DateTimeOffset.FromUnixTimeSeconds(bouncedTimestamp.GetInt64()).DateTime;
                                            if (eventItem.TryGetProperty("reason", out var bounceReason))
                                            {
                                                emailJob.BounceReason = bounceReason.GetString();
                                            }
                                            hasUpdates = true;
                                            _logger.LogInformation("✅ [STATUS_UPDATE] Updated to bounced status for email job {EmailJobId}", emailJob.Id);
                                        }
                                        break;

                                    case "dropped":
                                        if (emailJob.DroppedAt == null && 
                                            eventItem.TryGetProperty("timestamp", out var droppedTimestamp))
                                        {
                                            emailJob.Status = "dropped";
                                            emailJob.DroppedAt = DateTimeOffset.FromUnixTimeSeconds(droppedTimestamp.GetInt64()).DateTime;
                                            if (eventItem.TryGetProperty("reason", out var dropReason))
                                            {
                                                emailJob.DropReason = dropReason.GetString();
                                            }
                                            hasUpdates = true;
                                            _logger.LogInformation("✅ [STATUS_UPDATE] Updated to dropped status for email job {EmailJobId}", emailJob.Id);
                                        }
                                        break;
                                }
                            }
                        }
                    }
                }
            }
            else
            {
                _logger.LogWarning("⚠️ [STATUS_UPDATE] No messages found in Activity API response for email job {EmailJobId}", emailJob.Id);
            }

            if (hasUpdates)
            {
                emailJob.UpdatedAt = DateTime.UtcNow;
                await _emailJobRepository.UpdateAsync(emailJob);
                
                _logger.LogInformation("📧 [STATUS_UPDATE] Email job {EmailJobId} status updated from {OldStatus} to {NewStatus}", 
                    emailJob.Id, oldStatus, emailJob.Status);

                // Send real-time notification
                await _realTimeService.NotifyEmailStatusUpdateAsync(
                    emailJob.SentBy.ToString(), 
                    new EmailStatusUpdate
                    {
                        EmailJobId = emailJob.Id,
                        Status = emailJob.Status,
                        Timestamp = emailJob.UpdatedAt,
                        EmployeeName = emailJob.RecipientName,
                        Reason = emailJob.BounceReason ?? emailJob.DropReason
                    }
                );
            }
            else
            {
                _logger.LogDebug("ℹ️ [STATUS_UPDATE] No status updates needed for email job {EmailJobId}", emailJob.Id);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [STATUS_UPDATE] Error updating email status from Activity API for email job {EmailJobId}: {Message}", 
                emailJob.Id, ex.Message);
        }
    }

    private async Task<(string Name, string Email)> GetEmployeeInfoAsync(EmailJob emailJob)
    {
        try
        {
            _logger.LogDebug("👤 [EMPLOYEE_INFO] Getting employee info for email job {EmailJobId}", emailJob.Id);
            
            // Get the Excel upload to access the dynamic table data
            _logger.LogDebug("📊 [EMPLOYEE_INFO] Looking up Excel upload {ExcelUploadId} for email job {EmailJobId}", 
                emailJob.ExcelUploadId, emailJob.Id);
            
            var excelUpload = emailJob.ExcelUploadId.HasValue
                ? await _excelUploadRepository.GetByIdAsync(emailJob.ExcelUploadId.Value)
                : null;

            if (excelUpload?.ParsedData == null)
            {
                _logger.LogDebug("⚠️ [EMPLOYEE_INFO] Excel upload or parsed data not found for email job {EmailJobId}, using fallback", emailJob.Id);
                return (emailJob.RecipientName ?? "Unknown", emailJob.RecipientEmail ?? "");
            }

            _logger.LogDebug("✅ [EMPLOYEE_INFO] Found Excel upload for email job {EmailJobId}, parsing data", emailJob.Id);

            // Parse the dynamic data
            var dataDict = JsonSerializer.Deserialize<Dictionary<string, object>>(excelUpload.ParsedData);
            if (dataDict == null)
            {
                _logger.LogDebug("⚠️ [EMPLOYEE_INFO] Failed to parse Excel data for email job {EmailJobId}, using fallback", emailJob.Id);
                return (emailJob.RecipientName ?? "Unknown", emailJob.RecipientEmail ?? "");
            }

            _logger.LogDebug("📋 [EMPLOYEE_INFO] Successfully parsed Excel data with {Count} fields for email job {EmailJobId}", 
                dataDict.Count, emailJob.Id);

            // Extract employee name
            var employeeName = string.Empty;
            var employeeEmail = string.Empty;

            // Try to find name fields
            var nameFields = new[] { "name", "full_name", "employee_name", "first_name", "last_name" };
            _logger.LogDebug("🔍 [EMPLOYEE_INFO] Searching for name fields in data for email job {EmailJobId}", emailJob.Id);
            
            foreach (var fieldName in nameFields)
            {
                if (dataDict.TryGetValue(fieldName, out var nameValue) && !string.IsNullOrEmpty(nameValue?.ToString()))
                {
                    employeeName = nameValue.ToString()!;
                    _logger.LogDebug("✅ [EMPLOYEE_INFO] Found name field '{FieldName}' with value '{Value}' for email job {EmailJobId}", 
                        fieldName, employeeName, emailJob.Id);
                    break;
                }
            }

            // Try first_name and last_name separately
            if (string.IsNullOrEmpty(employeeName))
            {
                _logger.LogDebug("🔍 [EMPLOYEE_INFO] No single name field found, trying first_name and last_name for email job {EmailJobId}", emailJob.Id);
                
                var firstName = dataDict.TryGetValue("first_name", out var firstNameValue) ? firstNameValue?.ToString() : "";
                var lastName = dataDict.TryGetValue("last_name", out var lastNameValue) ? lastNameValue?.ToString() : "";
                
                if (!string.IsNullOrEmpty(firstName) || !string.IsNullOrEmpty(lastName))
                {
                    employeeName = $"{firstName} {lastName}".Trim();
                    _logger.LogDebug("✅ [EMPLOYEE_INFO] Combined first_name '{FirstName}' and last_name '{LastName}' to '{FullName}' for email job {EmailJobId}", 
                        firstName, lastName, employeeName, emailJob.Id);
                }
            }

            // Extract email
            var emailFields = new[] { "email", "email_address", "employee_email" };
            _logger.LogDebug("🔍 [EMPLOYEE_INFO] Searching for email fields in data for email job {EmailJobId}", emailJob.Id);
            
            foreach (var fieldName in emailFields)
            {
                if (dataDict.TryGetValue(fieldName, out var emailValue) && !string.IsNullOrEmpty(emailValue?.ToString()))
                {
                    employeeEmail = emailValue.ToString()!;
                    _logger.LogDebug("✅ [EMPLOYEE_INFO] Found email field '{FieldName}' with value '{Value}' for email job {EmailJobId}", 
                        fieldName, employeeEmail, emailJob.Id);
                    break;
                }
            }

            var resultName = string.IsNullOrEmpty(employeeName) ? emailJob.RecipientName ?? "Unknown" : employeeName;
            var resultEmail = string.IsNullOrEmpty(employeeEmail) ? emailJob.RecipientEmail ?? "" : employeeEmail;
            
            _logger.LogDebug("✅ [EMPLOYEE_INFO] Final employee info - Name: '{Name}', Email: '{Email}' for email job {EmailJobId}", 
                resultName, resultEmail, emailJob.Id);

            return (resultName, resultEmail);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [EMPLOYEE_INFO] Error getting employee info for email job {EmailJobId}: {Message}", 
                emailJob.Id, ex.Message);
            return (emailJob.RecipientName ?? "Unknown", emailJob.RecipientEmail ?? "");
        }
    }

    public async Task<PaginatedResponse<EmailJobSummaryDto>> GetEmailHistoryAsync(string tabId, GetEmailHistoryRequest request)
    {
        try
        {
            // Get the base queryable from the repository
            var query = _emailJobRepository.GetQueryable();

            // Filter by tab/letter type
            if (Guid.TryParse(tabId, out var letterTypeId))
            {
                query = query.Where(ej => ej.LetterTypeDefinitionId == letterTypeId);
            }

            // Apply filters
            if (!string.IsNullOrEmpty(request.Status))
            {
                query = query.Where(ej => ej.Status == request.Status);
            }

            if (!string.IsNullOrEmpty(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLower();
                query = query.Where(ej => 
                    (ej.RecipientName != null && ej.RecipientName.ToLower().Contains(searchTerm)) ||
                    (ej.RecipientEmail != null && ej.RecipientEmail.ToLower().Contains(searchTerm))
                );
            }

            if (request.FromDate.HasValue)
            {
                query = query.Where(ej => ej.CreatedAt >= request.FromDate.Value);
            }

            if (request.ToDate.HasValue)
            {
                query = query.Where(ej => ej.CreatedAt <= request.ToDate.Value);
            }

            // Apply sorting
            query = request.SortBy?.ToLower() switch
            {
                "createdat" => request.SortDirection == "asc" ? query.OrderBy(ej => ej.CreatedAt) : query.OrderByDescending(ej => ej.CreatedAt),
                "status" => request.SortDirection == "asc" ? query.OrderBy(ej => ej.Status) : query.OrderByDescending(ej => ej.Status),
                "recipientname" => request.SortDirection == "asc" ? query.OrderBy(ej => ej.RecipientName) : query.OrderByDescending(ej => ej.RecipientName),
                "recipientemail" => request.SortDirection == "asc" ? query.OrderBy(ej => ej.RecipientEmail) : query.OrderByDescending(ej => ej.RecipientEmail),
                _ => request.SortDirection == "asc" ? query.OrderBy(ej => ej.CreatedAt) : query.OrderByDescending(ej => ej.CreatedAt)
            };

            var totalCount = await query.CountAsync();
            var emailJobs = await query
                .Include(ej => ej.SentByUser)
                .Include(ej => ej.LetterTypeDefinition)
                .Include(ej => ej.ExcelUpload)
                .Include(ej => ej.Document)
                .Include(ej => ej.Signature)
                .Skip((request.Page - 1) * request.PageSize)
                .Take(request.PageSize)
                .ToListAsync();

            var emails = new List<EmailJobSummaryDto>();
            foreach (var job in emailJobs)
            {
                emails.Add(MapToEmailJobSummaryDto(job));
            }

            return new PaginatedResponse<EmailJobSummaryDto>
            {
                Items = emails,
                TotalCount = totalCount,
                Page = request.Page,
                PageSize = request.PageSize,
                TotalPages = (int)Math.Ceiling((double)totalCount / request.PageSize)
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting email history for tab: {TabId}", tabId);
            throw;
        }
    }

    public async Task<string?> GetEmailContentAsync(Guid emailJobId)
    {
        try
        {
            var emailJob = await _emailJobRepository.GetByIdAsync(emailJobId);
            return emailJob?.Content;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting email content for job: {EmailJobId}", emailJobId);
            throw;
        }
    }

    public async Task<EmailStatsDto> GetEmailStatsAsync(string tabId)
    {
        try
        {
            var query = _emailJobRepository.GetIncludingAsync().Result.AsQueryable();

            // Filter by tab/letter type
            if (Guid.TryParse(tabId, out var letterTypeId))
            {
                query = query.Where(ej => ej.LetterTypeDefinitionId == letterTypeId);
            }

            var now = DateTime.UtcNow;
            var today = now.Date;
            var weekStart = today.AddDays(-(int)today.DayOfWeek);
            var monthStart = new DateTime(now.Year, now.Month, 1);

            var totalEmails = await query.CountAsync();
            var deliveredEmails = await query.CountAsync(ej => ej.Status == "delivered");
            var pendingEmails = await query.CountAsync(ej => ej.Status == "pending");
            var failedEmails = await query.CountAsync(ej => ej.Status == "bounced" || ej.Status == "dropped");
            var bouncedEmails = await query.CountAsync(ej => ej.Status == "bounced");
            var openedEmails = await query.CountAsync(ej => ej.Status == "opened");

            var emailsToday = await query.CountAsync(ej => ej.CreatedAt >= today);
            var emailsThisWeek = await query.CountAsync(ej => ej.CreatedAt >= weekStart);
            var emailsThisMonth = await query.CountAsync(ej => ej.CreatedAt >= monthStart);

            var successRate = totalEmails > 0 ? (double)deliveredEmails / totalEmails * 100 : 0;

            // Calculate average delivery time
            var deliveredEmailsWithTimes = await query
                .Where(ej => ej.Status == "delivered" && ej.SentAt.HasValue)
                .Select(ej => new { ej.CreatedAt, ej.SentAt })
                .ToListAsync();

            var averageDeliveryTime = deliveredEmailsWithTimes.Any() 
                ? deliveredEmailsWithTimes.Average(ej => (ej.SentAt!.Value - ej.CreatedAt).TotalMinutes)
                : 0;

            // Status distribution
            var statusDistribution = await query
                .GroupBy(ej => ej.Status)
                .ToDictionaryAsync(g => g.Key, g => g.Count());

            // Hourly distribution (last 24 hours)
            var hourlyDistribution = await query
                .Where(ej => ej.CreatedAt >= now.AddHours(-24))
                .GroupBy(ej => ej.CreatedAt.Hour)
                .ToDictionaryAsync(g => g.Key.ToString(), g => g.Count());

            // Daily distribution (last 30 days)
            var dailyDistribution = await query
                .Where(ej => ej.CreatedAt >= now.AddDays(-30))
                .GroupBy(ej => ej.CreatedAt.Date)
                .ToDictionaryAsync(g => g.Key.ToString("yyyy-MM-dd"), g => g.Count());

            return new EmailStatsDto
            {
                TotalEmails = totalEmails,
                DeliveredEmails = deliveredEmails,
                PendingEmails = pendingEmails,
                FailedEmails = failedEmails,
                BouncedEmails = bouncedEmails,
                OpenedEmails = openedEmails,
                SuccessRate = successRate,
                AverageDeliveryTime = averageDeliveryTime,
                EmailsToday = emailsToday,
                EmailsThisWeek = emailsThisWeek,
                EmailsThisMonth = emailsThisMonth,
                StatusDistribution = statusDistribution,
                HourlyDistribution = hourlyDistribution,
                DailyDistribution = dailyDistribution
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting email stats for tab: {TabId}", tabId);
            throw;
        }
    }

    public async Task<object> GetInsightsAsync(string tabId, string timeRange)
    {
        try
        {
            var query = _emailJobRepository.GetIncludingAsync().Result.AsQueryable();

            // Filter by tab/letter type
            if (Guid.TryParse(tabId, out var letterTypeId))
            {
                query = query.Where(ej => ej.LetterTypeDefinitionId == letterTypeId);
            }

            // Apply time range filter
            var now = DateTime.UtcNow;
            var fromDate = timeRange switch
            {
                "7d" => now.AddDays(-7),
                "30d" => now.AddDays(-30),
                "90d" => now.AddDays(-90),
                "1y" => now.AddDays(-365),
                _ => now.AddDays(-30)
            };

            query = query.Where(ej => ej.CreatedAt >= fromDate);

            var emails = await query.ToListAsync();

            // Calculate insights
            var totalEmails = emails.Count;
            var deliveredEmails = emails.Count(ej => ej.Status == "delivered");
            var pendingEmails = emails.Count(ej => ej.Status == "pending");
            var failedEmails = emails.Count(ej => ej.Status == "bounced" || ej.Status == "dropped");
            var successRate = totalEmails > 0 ? (double)deliveredEmails / totalEmails * 100 : 0;

            // Calculate average delivery time
            var deliveredEmailsWithTimes = emails
                .Where(ej => ej.Status == "delivered" && ej.SentAt.HasValue)
                .ToList();

            var averageDeliveryTime = deliveredEmailsWithTimes.Any() 
                ? deliveredEmailsWithTimes.Average(ej => (ej.SentAt!.Value - ej.CreatedAt).TotalMinutes)
                : 0;

            // Daily stats
            var dailyStats = emails
                .GroupBy(ej => ej.CreatedAt.Date)
                .Select(g => new
                {
                    date = g.Key.ToString("yyyy-MM-dd"),
                    sent = g.Count(),
                    delivered = g.Count(ej => ej.Status == "delivered"),
                    failed = g.Count(ej => ej.Status == "bounced" || ej.Status == "dropped")
                })
                .OrderBy(x => x.date)
                .ToList();

            // Hourly stats
            var hourlyStats = emails
                .GroupBy(ej => ej.CreatedAt.Hour)
                .Select(g => new
                {
                    hour = g.Key,
                    count = g.Count()
                })
                .OrderBy(x => x.hour)
                .ToList();

            // Status distribution
            var statusDistribution = emails
                .GroupBy(ej => ej.Status)
                .Select(g => new
                {
                    status = g.Key,
                    count = g.Count(),
                    percentage = totalEmails > 0 ? (double)g.Count() / totalEmails * 100 : 0
                })
                .ToList();

            // Top recipients
            var topRecipients = emails
                .GroupBy(ej => new { ej.RecipientEmail, ej.RecipientName })
                .Select(g => new
                {
                    email = g.Key.RecipientEmail,
                    name = g.Key.RecipientName,
                    count = g.Count()
                })
                .OrderByDescending(x => x.count)
                .Take(10)
                .ToList();

            // Calculate trends
            var weeklyGrowth = 0.0;
            var monthlyGrowth = 0.0;
            var deliveryImprovement = 0.0;

            if (timeRange == "30d")
            {
                var firstWeek = emails.Where(ej => ej.CreatedAt >= now.AddDays(-7)).Count();
                var secondWeek = emails.Where(ej => ej.CreatedAt >= now.AddDays(-14) && ej.CreatedAt < now.AddDays(-7)).Count();
                weeklyGrowth = secondWeek > 0 ? (double)(firstWeek - secondWeek) / secondWeek * 100 : 0;

                var firstMonth = emails.Where(ej => ej.CreatedAt >= now.AddDays(-30)).Count();
                var secondMonth = emails.Where(ej => ej.CreatedAt >= now.AddDays(-60) && ej.CreatedAt < now.AddDays(-30)).Count();
                monthlyGrowth = secondMonth > 0 ? (double)(firstMonth - secondMonth) / secondMonth * 100 : 0;
            }

            return new
            {
                totalEmails,
                deliveredEmails,
                pendingEmails,
                failedEmails,
                successRate,
                averageDeliveryTime,
                dailyStats,
                hourlyStats,
                statusDistribution,
                topRecipients,
                trends = new
                {
                    weeklyGrowth,
                    monthlyGrowth,
                    deliveryImprovement
                }
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting insights for tab: {TabId}", tabId);
            throw;
        }
    }


    private async Task<T> ExecuteWithTimeoutAsync<T>(Func<Task<T>> operation, TimeSpan timeout, string operationName)
    {
        using var cts = new CancellationTokenSource(timeout);
        try
        {
            _logger.LogDebug("⏱️ [TIMEOUT-WRAPPER] Starting {OperationName} with timeout {Timeout}ms", operationName, timeout.TotalMilliseconds);
            
            var task = operation();
            var result = await task.WaitAsync(cts.Token);
            
            _logger.LogDebug("✅ [TIMEOUT-WRAPPER] {OperationName} completed successfully", operationName);
            return result;
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            _logger.LogWarning("⏰ [TIMEOUT-WRAPPER] {OperationName} timed out after {Timeout}ms", operationName, timeout.TotalMilliseconds);
            throw new TimeoutException($"Operation '{operationName}' timed out after {timeout.TotalSeconds} seconds");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [TIMEOUT-WRAPPER] Error in {OperationName}: {Message}", operationName, ex.Message);
            throw;
        }
    }

    public async Task<object> GetTabInsightsAsync(string tabId)
    {
        try
        {
            if (!Guid.TryParse(tabId, out var tabGuid))
            {
                throw new ArgumentException("Invalid tab ID");
            }

            // Total employees - get actual count from dynamic table data
            int totalEmployees = 0;
            try
            {
                // First try to get from dynamic table (Excel data)
                var tableSchema = await _dynamicTableService.GetTableSchemaByLetterTypeAsync(tabGuid);
                if (tableSchema != null && !string.IsNullOrEmpty(tableSchema.TableName))
                {
                    try
                    {
                        var connectionString = _configuration.GetConnectionString("DefaultConnection");
                        using var connection = new SqlConnection(connectionString);
                        await connection.OpenAsync();
                        
                        // Use a more efficient query with timeout
                        var countQuery = $"SELECT COUNT_BIG(*) FROM [{tableSchema.TableName}] WITH (NOLOCK)";
                        using var command = new SqlCommand(countQuery, connection);
                        command.CommandTimeout = 10; // 10 second timeout
                        var result = await command.ExecuteScalarAsync();
                        totalEmployees = result != null ? (int)(long)result : 0;
                        
                        _logger.LogInformation("[INSIGHTS] Found {TotalEmployees} employees in dynamic table for tab {TabId}", totalEmployees, tabId);
                    }
                    catch (Exception sqlEx)
                    {
                        _logger.LogWarning(sqlEx, "[INSIGHTS] SQL query failed for tab {TabId}, falling back to email job count", tabId);
                        // Fall back to email job count if SQL fails
                var emailJobs = await _emailJobRepository.GetByLetterTypeDefinitionIdAsync(tabGuid);
                totalEmployees = emailJobs
                    .Select(e => e.RecipientEmail)
                    .Distinct()
                    .Count();
                    }
                }
                else
                {
                    // Fallback to email job count if no dynamic table exists
                    var emailJobs = await _emailJobRepository.GetByLetterTypeDefinitionIdAsync(tabGuid);
                    totalEmployees = emailJobs
                        .Select(e => e.RecipientEmail)
                        .Distinct()
                        .Count();
                    
                    _logger.LogInformation("[INSIGHTS] No dynamic table found, using email job count: {TotalEmployees} for tab {TabId}", totalEmployees, tabId);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[INSIGHTS] Failed to get total employees for tab {TabId}", tabId);
                totalEmployees = 0;
            }

            // Email jobs for this tab - use efficient queries instead of loading all data
            var totalMailSent = await _emailJobRepository.GetSentEmailsByTabAsync(tabGuid);
            
            var pending = await _emailJobRepository.GetPendingEmailsByTabAsync(tabGuid);
            
            var notDelivered = await _emailJobRepository.GetFailedEmailsByTabAsync(tabGuid);

            return new { totalEmployees, totalMailSent, pending, notDelivered };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[INSIGHTS] Error computing insights for tab {TabId}", tabId);
            throw;
        }
    }

    public async Task<EmailTemplateDto?> GetEmailTemplateAsync(string tabId)
    {
        try
        {
            if (!Guid.TryParse(tabId, out var tabIdGuid))
            {
                throw new ArgumentException("Invalid tab ID");
            }

            var templates = await _emailTemplateRepository.GetAllAsync();
            var emailTemplate = templates.FirstOrDefault(et => et.LetterTypeDefinitionId == tabIdGuid);

            if (emailTemplate == null)
            {
                return null;
            }

            return new EmailTemplateDto
            {
                Id = emailTemplate.Id,
                LetterTypeDefinitionId = emailTemplate.LetterTypeDefinitionId,
                TabId = emailTemplate.TabId ?? string.Empty,
                Subject = emailTemplate.Subject,
                Content = emailTemplate.Content,
                CreatedAt = emailTemplate.CreatedAt,
                UpdatedAt = emailTemplate.UpdatedAt,
                CreatedBy = emailTemplate.CreatedBy.ToString()
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting email template for tab: {TabId}", tabId);
            throw;
        }
    }

    public async Task<EmailTemplateDto> SaveEmailTemplateAsync(string tabId, SaveEmailTemplateRequest request, string userId)
    {
        try
        {
            if (!Guid.TryParse(tabId, out var tabIdGuid))
            {
                throw new ArgumentException("Invalid tab ID");
            }

            var userIdGuid = Guid.Parse(userId);

            var templates = await _emailTemplateRepository.GetAllAsync();
            var existingTemplate = templates.FirstOrDefault(et => et.LetterTypeDefinitionId == tabIdGuid);

            if (existingTemplate != null)
            {
                // Update existing template
                existingTemplate.Subject = request.Subject;
                existingTemplate.Content = request.Content;
                existingTemplate.UpdatedAt = DateTime.UtcNow;
                
                await _emailTemplateRepository.UpdateAsync(existingTemplate);
                await _context.SaveChangesAsync();

                var dto = new EmailTemplateDto
                {
                    Id = existingTemplate.Id,
                    LetterTypeDefinitionId = existingTemplate.LetterTypeDefinitionId,
                    TabId = existingTemplate.TabId ?? string.Empty,
                    Subject = existingTemplate.Subject,
                    Content = existingTemplate.Content,
                    CreatedAt = existingTemplate.CreatedAt,
                    UpdatedAt = existingTemplate.UpdatedAt,
                    CreatedBy = existingTemplate.CreatedBy.ToString()
                };

                return dto;
            }
            else
            {
                // Create new template
                var newTemplate = new EmailTemplate
                {
                    Id = Guid.NewGuid(),
                    LetterTypeDefinitionId = tabIdGuid,
                    TabId = tabId, // Set the TabId field as well
                    Subject = request.Subject,
                    Content = request.Content,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                    CreatedBy = userIdGuid
                };

                await _emailTemplateRepository.AddAsync(newTemplate);
                await _context.SaveChangesAsync();

                var dto = new EmailTemplateDto
                {
                    Id = newTemplate.Id,
                    LetterTypeDefinitionId = newTemplate.LetterTypeDefinitionId,
                    TabId = newTemplate.TabId ?? string.Empty,
                    Subject = newTemplate.Subject,
                    Content = newTemplate.Content,
                    CreatedAt = newTemplate.CreatedAt,
                    UpdatedAt = newTemplate.UpdatedAt,
                    CreatedBy = newTemplate.CreatedBy.ToString()
                };

                return dto;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving email template for tab: {TabId}", tabId);
            throw;
        }
    }

    public async Task<EmailJobDto> UpdateEmailJobStatusAsync(Guid emailJobId, string status, string? errorMessage = null)
    {
        try
        {
            var emailJob = await _emailJobRepository.GetByIdAsync(emailJobId);
            if (emailJob == null)
            {
                throw new ArgumentException("Email job not found");
            }

            emailJob.Status = status;
            emailJob.UpdatedAt = DateTime.UtcNow;
            
            if (status == "sent")
            {
                emailJob.SentAt = DateTime.UtcNow;
            }
            else if ((status == "failed" || status == "queued") && !string.IsNullOrEmpty(errorMessage))
            {
                emailJob.ErrorMessage = errorMessage;
            }

            await _emailJobRepository.UpdateAsync(emailJob);

            _logger.LogInformation("Updated email job {EmailJobId} status to {Status}", emailJobId, status);
            
            // Invalidate email jobs cache for the user
            _cacheService.RemovePattern($"email_jobs:{emailJob.SentBy}:*");
            _logger.LogDebug("📦 [CACHE] Invalidated email jobs cache for user: {UserId}", emailJob.SentBy);
            
            return await MapToEmailJobDtoAsync(emailJob);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating email job status: {EmailJobId}", emailJobId);
            throw;
        }
    }

    public async Task<EmailJobDto> CreateEmailJobAsync(EmailJob emailJob)
    {
        try
        {
            // Use raw SQL to insert only the EmailJob without any related entities
            var sql = @"
                INSERT INTO [EmailJobs] 
                ([Id], [LetterTypeDefinitionId], [Subject], [Content], [Attachments], [Status], [SentBy], 
                 [RecipientEmail], [RecipientName], [SendGridMessageId], [TrackingId], [CreatedAt], [UpdatedAt], [SentAt], [RetryCount])
                VALUES 
                (@Id, @LetterTypeDefinitionId, @Subject, @Content, @Attachments, @Status, @SentBy, 
                 @RecipientEmail, @RecipientName, @SendGridMessageId, @TrackingId, @CreatedAt, @UpdatedAt, @SentAt, @RetryCount)";

            var parameters = new[]
            {
                new Microsoft.Data.SqlClient.SqlParameter("@Id", emailJob.Id),
                new Microsoft.Data.SqlClient.SqlParameter("@LetterTypeDefinitionId", emailJob.LetterTypeDefinitionId),
                new Microsoft.Data.SqlClient.SqlParameter("@Subject", emailJob.Subject ?? (object)DBNull.Value),
                new Microsoft.Data.SqlClient.SqlParameter("@Content", emailJob.Content ?? (object)DBNull.Value),
                new Microsoft.Data.SqlClient.SqlParameter("@Attachments", emailJob.Attachments ?? (object)DBNull.Value),
                new Microsoft.Data.SqlClient.SqlParameter("@Status", emailJob.Status),
                new Microsoft.Data.SqlClient.SqlParameter("@SentBy", emailJob.SentBy),
                new Microsoft.Data.SqlClient.SqlParameter("@RecipientEmail", emailJob.RecipientEmail ?? (object)DBNull.Value),
                new Microsoft.Data.SqlClient.SqlParameter("@RecipientName", emailJob.RecipientName ?? (object)DBNull.Value),
                new Microsoft.Data.SqlClient.SqlParameter("@SendGridMessageId", emailJob.SendGridMessageId ?? (object)DBNull.Value),
                new Microsoft.Data.SqlClient.SqlParameter("@TrackingId", emailJob.TrackingId ?? (object)DBNull.Value),
                new Microsoft.Data.SqlClient.SqlParameter("@CreatedAt", emailJob.CreatedAt),
                new Microsoft.Data.SqlClient.SqlParameter("@UpdatedAt", emailJob.UpdatedAt),
                new Microsoft.Data.SqlClient.SqlParameter("@SentAt", emailJob.SentAt ?? (object)DBNull.Value),
                new Microsoft.Data.SqlClient.SqlParameter("@RetryCount", emailJob.RetryCount)
            };

            await _context.Database.ExecuteSqlRawAsync(sql, parameters);

            _logger.LogInformation("Created email job {EmailJobId}", emailJob.Id);
            
            // Invalidate email jobs cache for the user
            _cacheService.RemovePattern($"email_jobs:{emailJob.SentBy}:*");
            _logger.LogDebug("📦 [CACHE] Invalidated email jobs cache for user: {UserId}", emailJob.SentBy);
            
            return await MapToEmailJobDtoAsync(emailJob);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating email job");
            throw;
        }
    }

    public Task<bool> ValidateEmailAddressAsync(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
            return Task.FromResult(false);

            // Basic email format validation
            var emailRegex = new System.Text.RegularExpressions.Regex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$");
            if (!emailRegex.IsMatch(email))
            return Task.FromResult(false);

            // Additional validation could be added here (e.g., DNS lookup, disposable email check, etc.)
            _logger.LogDebug("Email address {Email} validated successfully", email);
        return Task.FromResult(true);
    }
}
