namespace glebNehuelbutaInventario.Configuration;

public class ExportSettings
{
    public const string SectionName = "ExportSettings";

    public string ApiUrl { get; set; } = string.Empty;
    public string AuthIdentifier { get; set; } = string.Empty;
    public string AuthSecretKey { get; set; } = string.Empty;
    public List<int> BuildingIds { get; set; } = [];
    public string OutputDirectory { get; set; } = string.Empty;
    public string ConsolidatedFilePrefix { get; set; } = "Inventario_Consolidado";
    public string ExecutionTime { get; set; } = "00:00";
    public int DelayBetweenRequestsSeconds { get; set; } = 2;
    public bool RunImmediately { get; set; } = false;
}
