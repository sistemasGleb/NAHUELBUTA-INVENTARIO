namespace glebNehuelbutaInventario.Abstractions;

public interface IInventoryExportService
{
    //Task ExportAllBuildingsAsync(CancellationToken cancellationToken);
    Task ExportListBuildingsAsync(CancellationToken cancellationToken);
}
