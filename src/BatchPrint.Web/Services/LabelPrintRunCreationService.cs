using System.Globalization;
using BatchPrint.Web.Models;
using BatchPrint.Web.Models.Entities;
using BatchPrint.Web.Options;
using BatchPrint.Web.Repositories;
using BatchPrint.Web.Worker;
using Microsoft.Extensions.Options;

namespace BatchPrint.Web.Services;

public sealed class LabelPrintRunCreationService(
    ActiveRunState state,
    SourceDataRepository source,
    LabelPrintRunRepository runs,
    IOptionsMonitor<BatchPrintOptions> options,
    ILogger<LabelPrintRunCreationService> log)
{
    /// <summary>The query's output names: the LabelPrintItem columns and the fields sent to the Print API.</summary>
    private static readonly string[] Columns =
    [
        nameof(LabelPrintItem.InProcessGreenTagId),
        nameof(LabelPrintItem.JobNumber),
        nameof(LabelPrintItem.PartNumber),
        nameof(LabelPrintItem.Section),
        nameof(LabelPrintItem.GreenTagDescription),
        nameof(LabelPrintItem.PICommandCenter),
    ];

    /// <summary>
    /// Runs the source query, checks the result and creates the run (Created) with one item per row.
    /// Returns the errors that stopped it (empty on success).
    /// </summary>
    public async Task<IReadOnlyList<string>> LoadDataAsync(CancellationToken ct)
    {
        var errors = new List<string>();

        await state.ChangeAsync(async current =>
        {
            if (current is not null)
            {
                errors.Add($"Run #{current.RunId} is still open. Close or cancel it first.");
                return current;
            }

            try
            {
                var settings = options.CurrentValue;
                var data = await source.ReadGreenTagsAsync(settings.SourceQuery, settings.SourceQueryTimeoutSeconds, ct);
                var warnings = new List<string>();
                var items = Check(data, errors, warnings);
                if (errors.Count > 0) return null;

                var runId = await runs.CreateWithItemsAsync(settings, warnings.Count > 0 ? string.Join(Environment.NewLine, warnings) : null, items);
                return new ActiveRun(runId, LabelPrintRunStatus.Created, settings);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Load data failed.");
                errors.Add($"Load data failed: {ex.Message}");
                return null;
            }
        });

        return errors;
    }

    /// <summary>
    /// Errors (block Load data): no rows, a missing column, a row without an ID.
    /// Warning only: duplicate InProcessGreenTagId (one returned row = one label).
    /// </summary>
    private static List<LabelPrintItem> Check(SourceData data, List<string> errors, List<string> warnings)
    {
        var columns = data.Columns.ToList();
        var at = Columns.ToDictionary(name => name, name => columns.FindIndex(c => c.Equals(name, StringComparison.OrdinalIgnoreCase)));

        errors.AddRange(at.Where(c => c.Value < 0).Select(c => $"The query result has no {c.Key} column."));
        if (data.Rows.Count == 0) errors.Add("The query returned no rows.");
        if (errors.Count > 0) return [];

        var idAt = at[nameof(LabelPrintItem.InProcessGreenTagId)];
        var withoutId = data.Rows.Count(row => row[idAt] is null);
        if (withoutId > 0)
        {
            errors.Add($"{withoutId} row(s) have no InProcessGreenTagId.");
            return [];
        }

        string? Text(object?[] row, string column) =>
            row[at[column]] is { } value ? Convert.ToString(value, CultureInfo.InvariantCulture) : null;

        var items = data.Rows.Select((row, i) => new LabelPrintItem
        {
            SequenceNo = i + 1,
            InProcessGreenTagId = Convert.ToInt32(row[idAt], CultureInfo.InvariantCulture),
            JobNumber = Text(row, nameof(LabelPrintItem.JobNumber)),
            PartNumber = Text(row, nameof(LabelPrintItem.PartNumber)),
            Section = Text(row, nameof(LabelPrintItem.Section)),
            GreenTagDescription = Text(row, nameof(LabelPrintItem.GreenTagDescription)),
            PICommandCenter = Text(row, nameof(LabelPrintItem.PICommandCenter)),
        }).ToList();

        var duplicates = items.GroupBy(i => i.InProcessGreenTagId).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (duplicates.Count > 0)
        {
            warnings.Add($"{duplicates.Count} InProcessGreenTagId value(s) appear more than once, so they print more than once: "
                + string.Join(", ", duplicates.Take(10)) + (duplicates.Count > 10 ? ", …" : "") + ".");
        }

        return items;
    }
}
