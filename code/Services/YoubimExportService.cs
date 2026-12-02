using System.Net.Http.Json;
using glebNehuelbutaInventario.Abstractions;
using glebNehuelbutaInventario.Configuration;
using Microsoft.Extensions.Options;

namespace glebNehuelbutaInventario.Services;

public class YoubimExportService(
    ILogger<YoubimExportService> logger,
    IHttpClientFactory httpClientFactory,
    IOptions<ExportSettings> options) : IInventoryExportService
{
    private readonly ExportSettings _settings = options.Value;

    public async Task ExportAllBuildingsAsync(CancellationToken cancellationToken)
    {
        if (_settings.BuildingIds.Count == 0)
        {
            logger.LogWarning("No hay BuildingIds configurados en appsettings.json.");
            return;
        }

        logger.LogInformation("Iniciando exportación para {Count} edificios...", _settings.BuildingIds.Count);

        try
        {
            Directory.CreateDirectory(_settings.OutputDirectory);

            var client = httpClientFactory.CreateClient("YoubimClient");

            client.DefaultRequestHeaders.Remove("x-auth-identifier");
            client.DefaultRequestHeaders.Remove("x-auth-secret-key");

            if (!string.IsNullOrWhiteSpace(_settings.AuthIdentifier))
            {
                client.DefaultRequestHeaders.Add("x-auth-identifier", _settings.AuthIdentifier);
            }

            if (!string.IsNullOrWhiteSpace(_settings.AuthSecretKey))
            {
                client.DefaultRequestHeaders.Add("x-auth-secret-key", _settings.AuthSecretKey);
            }

            for (int i = 0; i < _settings.BuildingIds.Count; i++)
            {
                if (cancellationToken.IsCancellationRequested) break;

                var buildingId = _settings.BuildingIds[i];
                await DownloadBuildingExcelAsync(client, buildingId, cancellationToken);

                bool isLastItem = i == _settings.BuildingIds.Count - 1;
                if (!isLastItem && _settings.DelayBetweenRequestsSeconds > 0)
                {
                    logger.LogInformation("Esperando {Seconds}s antes de la siguiente petición...",
                        _settings.DelayBetweenRequestsSeconds);

                    await Task.Delay(TimeSpan.FromSeconds(_settings.DelayBetweenRequestsSeconds), cancellationToken);
                }
            }

            logger.LogInformation("Proceso de exportación finalizado.");
        }
        catch (TaskCanceledException)
        {
            logger.LogWarning("Proceso de exportación cancelado por detención del servicio.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ocurrió un error general durante la exportación.");
        }
    }

    private async Task DownloadBuildingExcelAsync(HttpClient client, int buildingId, CancellationToken cancellationToken)
    {
        try
        {
            logger.LogInformation("Solicitando exportación para BuildingId: {BuildingId}...", buildingId);

            using var request = new HttpRequestMessage(HttpMethod.Post, _settings.ApiUrl)
            {
                Content = JsonContent.Create(new { buildingId })
            };

            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                logger.LogError("Error HTTP {StatusCode} al exportar BuildingId {BuildingId}. Detalle: {Error}",
                    response.StatusCode, buildingId, errorContent);
                return;
            }

            var serverFileName = response.Content.Headers.ContentDisposition?.FileName?.Trim('"');
            var baseName = string.IsNullOrWhiteSpace(serverFileName)
                ? "Inventario.xlsx"
                : serverFileName;

            var fileName = $"Building_{buildingId}_{DateTime.Now:yyyyMMdd_HHmmss}_{baseName}";
            var fullPath = Path.Combine(_settings.OutputDirectory, fileName);

            await using var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var fileStream = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true);
            await contentStream.CopyToAsync(fileStream, cancellationToken);

            logger.LogInformation("Archivo guardado correctamente: {FullPath}", fullPath);
        }
        catch (Exception ex) when (ex is not TaskCanceledException)
        {
            logger.LogError(ex, "Fallo al descargar el archivo para BuildingId {BuildingId}", buildingId);
        }
    }
}
