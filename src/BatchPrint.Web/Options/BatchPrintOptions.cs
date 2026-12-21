using System.ComponentModel.DataAnnotations;

namespace BatchPrint.Web.Options;

/// <summary>
/// The BatchPrint section. Copied into each run (LabelPrintRun.ConfigSnapshot) at Load data,
/// so the worker uses the values the run was created with, even if the file changes mid-run.
/// </summary>
public sealed class BatchPrintOptions
{
    public const string Section = "BatchPrint";

    [Required] public string SourceQuery { get; set; } = "";
    [Range(1, 3600)] public int SourceQueryTimeoutSeconds { get; set; } = 120;
    [Range(1, 50)] public int MaxOutstandingPrintJobs { get; set; } = 5;
    [Required] public string PrinterName { get; set; } = "";
    [Required] public string Template { get; set; } = "";
    [Range(1, 100)] public int Copies { get; set; } = 1;
    [Required] public string Username { get; set; } = "";
    public bool PauseWhenNotAcknowledged { get; set; } = true;
    public bool PauseWhenJobFails { get; set; } = true;
    public bool PauseWhenJobTimesOut { get; set; } = true;
    [Range(250, 60_000)] public int StatusCheckIntervalMs { get; set; } = 2000;
    [Range(1, 1440)] public int JobStatusTimeoutMinutes { get; set; } = 10;
}
