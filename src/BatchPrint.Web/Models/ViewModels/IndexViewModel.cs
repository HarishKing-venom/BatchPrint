namespace BatchPrint.Web.Models.ViewModels;

/// <summary>The one page: start screen when Run is null, run screen otherwise.</summary>
public sealed class IndexViewModel
{
    public StatusPanelViewModel? Run { get; set; }
    public IReadOnlyList<string> LoadErrors { get; set; } = [];
    public int RefreshMs { get; set; }

    public string? Query { get; set; }
    public IReadOnlyList<ItemRow>? FindResults { get; set; }
}
