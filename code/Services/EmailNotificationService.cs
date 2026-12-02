using glebNehuelbutaInventario.Abstractions;
using glebNehuelbutaInventario.Configuration;
using glebNehuelbutaInventario.Models;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using System.Net;
using System.Text;

namespace glebNehuelbutaInventario.Services;

public class EmailNotificationService(
    ILogger<EmailNotificationService> logger,
    IOptions<EmailSettings> options) : IEmailNotificationService
{
    private readonly EmailSettings _settings = options.Value;

    public async Task SendProcessSummaryAsync(ExportProcessReport report, CancellationToken cancellationToken)
    {
        if (!_settings.Enabled)
        {
            logger.LogInformation("Envío de correo deshabilitado en configuración.");
            return;
        }

        if (_settings.Recipients.Count == 0)
        {
            logger.LogWarning("No hay destinatarios configurados en EmailSettings:Recipients.");
            return;
        }

        try
        {
            logger.LogInformation("Preparando correo de resumen para {Count} destinatarios...", _settings.Recipients.Count);

            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(_settings.SenderName, _settings.SenderEmail));

            foreach (var recipient in _settings.Recipients.Where(r => !string.IsNullOrWhiteSpace(r)))
            {
                message.To.Add(MailboxAddress.Parse(recipient.Trim()));
            }

            var statusLabel = GetOverallStatusText(report);
            message.Subject = $"{_settings.SubjectPrefix} Resumen Ejecución Diaria - {statusLabel} ({report.EndTime:dd/MM/yyyy})";

            var bodyBuilder = new BodyBuilder
            {
                HtmlBody = BuildHtmlReport(report)
            };

            message.Body = bodyBuilder.ToMessageBody();

            using var smtpClient = new SmtpClient();
            var secureSocketOption = _settings.UseSsl
                ? SecureSocketOptions.SslOnConnect
                : SecureSocketOptions.StartTlsWhenAvailable;

            await smtpClient.ConnectAsync(_settings.SmtpHost, _settings.SmtpPort, secureSocketOption, cancellationToken);

            if (!string.IsNullOrWhiteSpace(_settings.Username))
            {
                await smtpClient.AuthenticateAsync(_settings.Username, _settings.Password, cancellationToken);
            }

            await smtpClient.SendAsync(message, cancellationToken);
            await smtpClient.DisconnectAsync(true, cancellationToken);

            logger.LogInformation("Correo de resumen enviado exitosamente.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Error al enviar el correo de notificación.");
        }
    }

    private static string GetOverallStatusText(ExportProcessReport report)
    {
        if (!string.IsNullOrWhiteSpace(report.GeneralErrorMessage) || report.SuccessfulBuildingsCount == 0)
            return "ERROR";

        return report.FailedBuildingsCount > 0 ? "COMPLETADO CON OBSERVACIONES" : "EXITOSO";
    }

    private static string BuildHtmlReport(ExportProcessReport report)
    {
        var statusText = GetOverallStatusText(report);
        var badgeColor = statusText switch
        {
            "EXITOSO" => "#198754",
            "COMPLETADO CON OBSERVACIONES" => "#fd7e14",
            _ => "#dc3545"
        };

        var sb = new StringBuilder();
        sb.Append("""
        <!DOCTYPE html>
        <html lang="es">
        <head>
            <meta charset="UTF-8">
            <style>
                body { font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif; color: #333; background-color: #f4f6f9; margin: 0; padding: 20px; }
                .container { max-width: 720px; margin: 0 auto; background: #ffffff; border-radius: 8px; overflow: hidden; box-shadow: 0 2px 8px rgba(0,0,0,0.08); }
                .header { background-color: #1b365d; color: #ffffff; padding: 20px 25px; }
                .header h2 { margin: 0; font-size: 20px; }
                .content { padding: 25px; }
                .badge { display: inline-block; padding: 5px 12px; color: #fff; font-weight: bold; border-radius: 4px; font-size: 13px; }
                .summary-box { background-color: #f8f9fa; border-left: 4px solid #1b365d; padding: 15px; margin: 20px 0; border-radius: 4px; }
                .summary-box p { margin: 6px 0; font-size: 14px; }
                table { width: 100%; border-collapse: collapse; margin-top: 15px; font-size: 14px; }
                th { background-color: #e9ecef; color: #212529; text-align: left; padding: 10px 12px; border-bottom: 2px solid #dee2e6; }
                td { padding: 10px 12px; border-bottom: 1px solid #dee2e6; }
                .status-ok { color: #198754; font-weight: bold; }
                .status-err { color: #dc3545; font-weight: bold; }
                .footer { background-color: #f1f3f5; color: #6c757d; font-size: 12px; text-align: center; padding: 15px; }
            </style>
        </head>
        <body>
            <div class="container">
                <div class="header">
                    <h2>Resumen de Exportación y Consolidación de Inventario</h2>
                </div>
                <div class="content">
        """);

        sb.Append($"<p>Estado del proceso: <span class=\"badge\" style=\"background-color:{badgeColor};\">{statusText}</span></p>");

        if (!string.IsNullOrWhiteSpace(report.GeneralErrorMessage))
        {
            sb.Append($"<div style=\"background:#f8d7da;color:#842029;padding:12px;border-radius:4px;margin-bottom:15px;\"><strong>Error General:</strong> {WebUtility.HtmlEncode(report.GeneralErrorMessage)}</div>");
        }

        var consolidatedDisplay = string.IsNullOrWhiteSpace(report.ConsolidatedFilePath)
            ? "No generado"
            : WebUtility.HtmlEncode(report.ConsolidatedFilePath);

        sb.Append($"""
                    <div class="summary-box">
                        <p><strong>Inicio de ejecución:</strong> {report.StartTime:dd/MM/yyyy HH:mm:ss}</p>
                        <p><strong>Término de ejecución:</strong> {report.EndTime:dd/MM/yyyy HH:mm:ss} (Duración: {report.Duration:mm\:ss} min)</p>
                        <p><strong>Edificios procesados:</strong> {report.SuccessfulBuildingsCount} exitosos / {report.FailedBuildingsCount} con error</p>
                        <p><strong>Total registros consolidados:</strong> {report.TotalRecordsConsolidated:N0}</p>
                        <p><strong>Archivo consolidado:</strong> {consolidatedDisplay}</p>
                    </div>

                    <h3>Detalle por Edificio (BuildingId)</h3>
                    <table>
                        <thead>
                            <tr>
                                <th>BuildingId</th>
                                <th>Descarga API</th>
                                <th>Consolidación</th>
                                <th>Registros</th>
                                <th>Observación</th>
                            </tr>
                        </thead>
                        <tbody>
        """);

        foreach (var item in report.BuildingDetails)
        {
            var downloadStatus = item.IsDownloaded
                ? "<span class=\"status-ok\">OK</span>"
                : "<span class=\"status-err\">Falló</span>";

            var consolidateStatus = item.IsConsolidated
                ? "<span class=\"status-ok\">Procesado</span>"
                : "<span class=\"status-err\">Error</span>";

            sb.Append($"""
                            <tr>
                                <td><strong>{item.BuildingId}</strong></td>
                                <td>{downloadStatus}</td>
                                <td>{consolidateStatus}</td>
                                <td>{item.RecordsCount:N0}</td>
                                <td>{WebUtility.HtmlEncode(item.StatusMessage)}</td>
                            </tr>
            """);
        }

        sb.Append("""
                        </tbody>
                    </table>
                </div>
                <div class="footer">
                    Mensaje generado automáticamente por el servicio <strong>glebNehuelbutaInventario</strong>.
                </div>
            </div>
        </body>
        </html>
        """);

        return sb.ToString();
    }
}
