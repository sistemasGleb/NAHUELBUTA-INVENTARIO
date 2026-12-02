using ClosedXML.Excel;
using glebNehuelbutaInventario.Abstractions;
using glebNehuelbutaInventario.Configuration;
using glebNehuelbutaInventario.Models;
using Microsoft.Extensions.Options;

namespace glebNehuelbutaInventario.Services;

public class ExcelConsolidationService(
    ILogger<ExcelConsolidationService> logger,
    IOptions<ExportSettings> options) : IExcelConsolidationService
{
    private readonly ExportSettings _settings = options.Value;
    private const int TotalColumns = 17;

    private static readonly string[] DefaultDescriptiveHeaders =
    [
        "Id Elemento",
        "Id Tipo Elemento",
        "Id Calzada",
        "Id Faja",
        "Id Lado",
        "Nombre Elemento",
        "Tipo Elemento",
        "DM Inicio",
        "DM Fin",
        "Longitud",
        "Latitud",
        "Longitud Geo",
        "Altitud",
        "Tramo",
        "SubTramo",
        "Sector",
        "SubSector"
    ];

    public Task<string?> ConsolidateFilesAsync(
        IEnumerable<(int BuildingId, string FilePath)> downloadedFiles,
        ExportProcessReport report,
        CancellationToken cancellationToken)
    {
        var files = downloadedFiles.Where(f => File.Exists(f.FilePath)).ToList();

        if (files.Count == 0)
        {
            logger.LogWarning("No hay archivos Excel válidos para consolidar.");
            return Task.FromResult<string?>(null);
        }

        var consolidateDir = Path.Combine(_settings.OutputDirectory, "consolidate");
        var processedDir = Path.Combine(_settings.OutputDirectory, "procesados");
        var errorDir = Path.Combine(_settings.OutputDirectory, "error");

        Directory.CreateDirectory(consolidateDir);
        Directory.CreateDirectory(processedDir);
        Directory.CreateDirectory(errorDir);

        var successfullyProcessedFiles = new List<string>();

        try
        {
            logger.LogInformation("Iniciando consolidación de {Count} archivos Excel...", files.Count);

            using var consolidatedWorkbook = new XLWorkbook();
            var targetSheet = consolidatedWorkbook.Worksheets.Add("InventarioConsolidado");

            bool headersInitialized = false;
            int currentTargetRow = 2;
            int totalRecords = 0;

            foreach (var (buildingId, filePath) in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var sourceFileName = Path.GetFileName(filePath);
                var detail = report.BuildingDetails.FirstOrDefault(d => d.BuildingId == buildingId);

                try
                {
                    using var sourceWorkbook = new XLWorkbook(filePath);
                    var sourceSheet = sourceWorkbook.Worksheets.First();
                    var lastSourceRow = sourceSheet.LastRowUsed()?.RowNumber() ?? 0;

                    if (lastSourceRow == 0)
                    {
                        logger.LogWarning("El archivo {File} está vacío. Se moverá a 'error'.", sourceFileName);
                        if (detail != null) detail.StatusMessage = "Archivo Excel vacío (0 filas).";
                        MoveFileSafe(filePath, errorDir);
                        continue;
                    }

                    var (headerRowIndex, dataStartRow) = DetectStructure(sourceSheet, lastSourceRow);

                    if (!headersInitialized)
                    {
                        WriteHeaders(targetSheet, sourceSheet, headerRowIndex);
                        headersInitialized = true;
                    }

                    if (lastSourceRow < dataStartRow)
                    {
                        logger.LogWarning("El archivo {File} (BuildingId {BuildingId}) no contiene registros de datos.",
                            sourceFileName, buildingId);
                        if (detail != null) detail.StatusMessage = "Sin registros de datos bajo el encabezado.";
                        MoveFileSafe(filePath, errorDir);
                        continue;
                    }

                    int rowsInFile = 0;
                    for (int row = dataStartRow; row <= lastSourceRow; row++)
                    {
                        if (sourceSheet.Row(row).IsEmpty()) continue;

                        for (int col = 1; col <= TotalColumns; col++)
                        {
                            targetSheet.Cell(currentTargetRow, col).Value = sourceSheet.Cell(row, col).Value;
                        }

                        targetSheet.Cell(currentTargetRow, TotalColumns + 1).Value = buildingId;
                        currentTargetRow++;
                        rowsInFile++;
                    }

                    totalRecords += rowsInFile;
                    successfullyProcessedFiles.Add(filePath);

                    if (detail != null)
                    {
                        detail.IsConsolidated = true;
                        detail.RecordsCount = rowsInFile;
                        detail.StatusMessage = "Descargado y consolidado correctamente.";
                    }

                    logger.LogInformation("Se anexaron {Rows} registros del BuildingId {BuildingId}.", rowsInFile, buildingId);
                }
                catch (Exception fileEx) when (fileEx is not OperationCanceledException)
                {
                    logger.LogError(fileEx, "Error al procesar el archivo {File} (BuildingId {BuildingId}).",
                        sourceFileName, buildingId);

                    if (detail != null)
                    {
                        detail.IsConsolidated = false;
                        detail.StatusMessage = $"Error en consolidación: {fileEx.Message}";
                    }

                    MoveFileSafe(filePath, errorDir);
                }
            }

            if (!headersInitialized || successfullyProcessedFiles.Count == 0)
            {
                logger.LogWarning("No se pudo consolidar ningún archivo válido.");
                return Task.FromResult<string?>(null);
            }

            targetSheet.Columns().AdjustToContents();

            var outputFileName = $"{_settings.ConsolidatedFilePrefix}_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";
            var outputPath = Path.Combine(consolidateDir, outputFileName);

            consolidatedWorkbook.SaveAs(outputPath);

            report.ConsolidatedFilePath = outputPath;
            report.TotalRecordsConsolidated = totalRecords;

            logger.LogInformation("Archivo consolidado generado en: {Path} (Total registros: {Total})",
                outputPath, totalRecords);

            foreach (var processedFile in successfullyProcessedFiles)
            {
                MoveFileSafe(processedFile, processedDir);
            }

            return Task.FromResult<string?>(outputPath);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Error crítico al generar el archivo consolidado.");
            report.GeneralErrorMessage = $"Error crítico en consolidación: {ex.Message}";

            foreach (var pendingFile in successfullyProcessedFiles)
            {
                MoveFileSafe(pendingFile, errorDir);
            }

            return Task.FromResult<string?>(null);
        }
    }

    private static (int? HeaderRowIndex, int DataStartRow) DetectStructure(IXLWorksheet sheet, int lastRow)
    {
        int maxScanRow = Math.Min(lastRow, 25);

        for (int r = 1; r <= maxScanRow; r++)
        {
            var firstCellText = sheet.Cell(r, 1).GetString().Trim();

            if (firstCellText.StartsWith("SIC_NS_", StringComparison.OrdinalIgnoreCase))
            {
                return (r + 1, r + 2);
            }

            if (firstCellText.Equals("Id Elemento", StringComparison.OrdinalIgnoreCase) ||
                firstCellText.Equals("IdElemento", StringComparison.OrdinalIgnoreCase))
            {
                return (r, r + 1);
            }
        }

        return (null, 1);
    }

    private static void WriteHeaders(IXLWorksheet targetSheet, IXLWorksheet sourceSheet, int? headerRowIndex)
    {
        for (int col = 1; col <= TotalColumns; col++)
        {
            var headerCell = targetSheet.Cell(1, col);
            headerCell.Value = headerRowIndex.HasValue
                ? sourceSheet.Cell(headerRowIndex.Value, col).Value
                : DefaultDescriptiveHeaders[col - 1];

            headerCell.Style.Font.Bold = true;
            headerCell.Style.Fill.BackgroundColor = XLColor.LightGray;
        }

        var buildingIdHeader = targetSheet.Cell(1, TotalColumns + 1);
        buildingIdHeader.Value = "BuildingId";
        buildingIdHeader.Style.Font.Bold = true;
        buildingIdHeader.Style.Fill.BackgroundColor = XLColor.LightGray;
    }

    private void MoveFileSafe(string sourceFilePath, string destinationDirectory)
    {
        try
        {
            if (!File.Exists(sourceFilePath)) return;

            var fileName = Path.GetFileName(sourceFilePath);
            var destinationPath = Path.Combine(destinationDirectory, fileName);

            File.Move(sourceFilePath, destinationPath, overwrite: true);
            logger.LogInformation("Archivo movido: {File} -> {DestinationDir}", fileName, Path.GetFileName(destinationDirectory));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "No se pudo mover el archivo {Source} hacia {DestinationDir}",
                sourceFilePath, destinationDirectory);
        }
    }
}
