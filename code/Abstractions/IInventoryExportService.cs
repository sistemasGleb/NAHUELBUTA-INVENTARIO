namespace glebNehuelbutaInventario.Abstractions;

public interface IInventoryExportService
{
    Task ExportListBuildingsAsync(CancellationToken cancellationToken);
}
