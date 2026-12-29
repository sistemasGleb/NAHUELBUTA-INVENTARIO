namespace glebNehuelbutaInventario.Models;

public class ExportProcessReport
{
    public DateTime StartTime { get; set; } = DateTime.Now;
    public DateTime EndTime { get; set; }
    public string? DownloadedFilePath { get; set; }
    public string? GeneralErrorMessage { get; set; }
    public List<BuildingExecutionDetail> BuildingDetails { get; set; } = [];

    public TimeSpan Duration => EndTime >= StartTime ? EndTime - StartTime : TimeSpan.Zero;
    public int SuccessfulBuildingsCount => BuildingDetails.Count(b => b.IsDownloaded);
    public int FailedBuildingsCount => BuildingDetails.Count(b => !b.IsDownloaded);
}

public class BuildingExecutionDetail
{
    public int BuildingId { get; set; }
    public bool IsDownloaded { get; set; }
    public string StatusMessage { get; set; } = string.Empty;
}
