using System.ComponentModel.DataAnnotations;

namespace BatchPrint.Web.Options;

/// <summary>The Ui section. Read live.</summary>
public sealed class UiOptions
{
    public const string Section = "Ui";

    /// <summary>Times are stored as UTC and shown in this time zone.</summary>
    [Required] public string TimeZone { get; set; } = "UTC";

    [Range(250, 60_000)] public int StatusPanelRefreshMs { get; set; } = 1000;
}
