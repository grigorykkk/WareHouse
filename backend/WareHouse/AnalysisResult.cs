namespace WarehouseSystem;

public class AnalysisResult
{
    public int WarehouseId { get; set; }

    public string? Address { get; set; }

    public bool HasIssues { get; set; }

    public bool NeedsSortingOptimization { get; set; }

    public bool NeedsExpiredRemoval { get; set; }

    public bool NeedsTypeCorrection { get; set; }

    public decimal UsedVolume { get; set; }

    public decimal FreeVolume { get; set; }

    public string? Comment { get; set; }
}
