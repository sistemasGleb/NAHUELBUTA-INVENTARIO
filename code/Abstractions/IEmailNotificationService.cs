using glebNehuelbutaInventario.Models;

namespace glebNehuelbutaInventario.Abstractions;

public interface IEmailNotificationService
{
    Task SendProcessSummaryAsync(ExportProcessReport report, CancellationToken cancellationToken);
}
