using DocHub.Core.Entities;

namespace DocHub.Core.Interfaces.Repositories;

public interface IEmailTemplateRepository : IRepository<EmailTemplate>
{
    Task<EmailTemplate?> GetByTabIdAsync(string tabId);
    Task<IEnumerable<EmailTemplate>> GetActiveTemplatesAsync();
    Task<IEnumerable<EmailTemplate>> GetByUserIdAsync(Guid userId);
}
