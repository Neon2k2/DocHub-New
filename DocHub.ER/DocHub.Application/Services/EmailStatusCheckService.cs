using DocHub.Core.Interfaces;
using DocHub.Core.Interfaces.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DocHub.Application.Services;

public class EmailStatusCheckService : BackgroundService
{
    private readonly ILogger<EmailStatusCheckService> _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly TimeSpan _checkInterval = TimeSpan.FromMinutes(5);

    public EmailStatusCheckService(
        ILogger<EmailStatusCheckService> logger,
        IServiceProvider serviceProvider)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CheckEmailStatuses(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking email statuses");
            }

            await Task.Delay(_checkInterval, stoppingToken);
        }
    }

    private async Task CheckEmailStatuses(CancellationToken stoppingToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var emailJobRepository = scope.ServiceProvider.GetRequiredService<IEmailJobRepository>();

        // Get pending emails
        var pendingEmails = await emailJobRepository.GetByStatusAsync("pending");
        
        foreach (var email in pendingEmails)
        {
            if (stoppingToken.IsCancellationRequested)
                break;

            // Simple status update based on time
            var timeSinceSent = DateTime.UtcNow - email.CreatedAt;
            
            if (timeSinceSent > TimeSpan.FromMinutes(5))
            {
                email.Status = "delivered";
                email.DeliveredAt = DateTime.UtcNow;
                email.UpdatedAt = DateTime.UtcNow;
                
                await emailJobRepository.UpdateAsync(email);
                _logger.LogInformation("📧 [EMAIL-STATUS] Updated email {EmailId} status to delivered", email.Id);
            }
        }
    }
}