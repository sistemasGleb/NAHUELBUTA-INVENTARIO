using glebNehuelbutaInventario.Models;

namespace glebNehuelbutaInventario.Abstractions;

public interface IExcelConsolidationService
{
    Task<string?> ConsolidateFilesAsync(
        IEnumerable<(int BuildingId, string FilePath)> downloadedFiles,
        ExportProcessReport report,
        CancellationToken cancellationToken);
}
