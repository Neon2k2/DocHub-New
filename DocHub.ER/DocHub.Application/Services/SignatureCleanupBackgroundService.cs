using DocHub.Core.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DocHub.Application.Services;

public class SignatureCleanupBackgroundService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<SignatureCleanupBackgroundService> _logger;
    private readonly TimeSpan _cleanupInterval = TimeSpan.FromHours(1); // Run every hour

    public SignatureCleanupBackgroundService(IServiceProvider serviceProvider, ILogger<SignatureCleanupBackgroundService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("🧹 [SIGNATURE-CLEANUP] Background cleanup service started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var fileService = scope.ServiceProvider.GetRequiredService<IFileManagementService>();

                // Existing: signatures based on ExpiresAt
                await fileService.CleanupExpiredSignaturesAsync();

                // New: excel uploads older than 1 hour
                await fileService.CleanupOldExcelUploadsAsync(TimeSpan.FromHours(1));

                // New: generated files older than 3 days
                await fileService.CleanupOldGeneratedDocumentsAsync(TimeSpan.FromDays(3));

                // New: document folder older than 3 days
                await fileService.CleanupOldDocumentFolderAsync(TimeSpan.FromDays(3));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ [SIGNATURE-CLEANUP] Error during background cleanup");
            }

            await Task.Delay(_cleanupInterval, stoppingToken);
        }

        _logger.LogInformation("🧹 [SIGNATURE-CLEANUP] Background cleanup service stopped");
    }
}
