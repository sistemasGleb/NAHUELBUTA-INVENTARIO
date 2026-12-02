namespace glebNehuelbutaInventario.Abstractions;

public interface IInventoryExportService
{
    Task ExportAllBuildingsAsync(CancellationToken cancellationToken);
}
