using System.ComponentModel.DataAnnotations;

namespace BatchPrint.Web.Options;

/// <summary>The LabelPrintApi section. Read live.</summary>
public sealed class LabelPrintApiOptions
{
    public const string Section = "LabelPrintApi";

    [Required, Url] public string BaseUrl { get; set; } = "";
    [Required] public string SubmitPath { get; set; } = "";

    [Required, RegularExpression(@".*\{ackId\}.*", ErrorMessage = "StatusPathTemplate must contain {ackId}.")]
    public string StatusPathTemplate { get; set; } = "";

    /// <summary>Longer than the Print API's own 30 s timeout.</summary>
    [Range(31, 300)] public int TimeoutSeconds { get; set; } = 35;

    [MinLength(1)] public string[] CompletedStatuses { get; set; } = [];
    [MinLength(1)] public string[] FailedStatuses { get; set; } = [];
}
