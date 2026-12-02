namespace glebNehuelbutaInventario.Models;

public class ExportProcessReport
{
    public DateTime StartTime { get; set; } = DateTime.Now;
    public DateTime EndTime { get; set; }
    public string? ConsolidatedFilePath { get; set; }
    public int TotalRecordsConsolidated { get; set; }
    public string? GeneralErrorMessage { get; set; }
    public List<BuildingExecutionDetail> BuildingDetails { get; set; } = [];

    public TimeSpan Duration => EndTime - StartTime;
    public int SuccessfulBuildingsCount => BuildingDetails.Count(b => b.IsConsolidated);
    public int FailedBuildingsCount => BuildingDetails.Count(b => !b.IsConsolidated);
}

public class BuildingExecutionDetail
{
    public int BuildingId { get; set; }
    public bool IsDownloaded { get; set; }
    public bool IsConsolidated { get; set; }
    public int RecordsCount { get; set; }
    public string StatusMessage { get; set; } = string.Empty;
}
