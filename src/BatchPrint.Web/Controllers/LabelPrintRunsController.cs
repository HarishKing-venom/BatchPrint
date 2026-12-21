using BatchPrint.Web.Models;
using BatchPrint.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace BatchPrint.Web.Controllers;

/// <summary>
/// Every endpoint. Commands are plain form posts that redirect back to the page
/// (antiforgery is checked globally, see Program.cs).
/// </summary>
public sealed class LabelPrintRunsController(
    LabelPrintRunQueryService queries,
    LabelPrintRunCreationService creation,
    LabelPrintRunCommandService commands,
    ReprintService reprints) : Controller
{
    /// <summary>Start screen or run screen. <paramref name="q"/> = Find label (ID, PartNumber or JobNumber).</summary>
    [HttpGet("/")]
    public async Task<IActionResult> Index(string? q) => View(await queries.GetIndexAsync(q));

    [HttpGet("/runs/{id:int}/status-panel")]
    public async Task<IActionResult> StatusPanel(int id) =>
        await queries.GetStatusPanelAsync(id) is { } panel ? PartialView("_StatusPanel", panel) : NotFound();

    [HttpPost("/runs")]
    public async Task<IActionResult> LoadData(CancellationToken ct)
    {
        var errors = await creation.LoadDataAsync(ct);
        if (errors.Count == 0) return RedirectToAction(nameof(Index));

        var model = await queries.GetIndexAsync(null);
        model.LoadErrors = errors;
        return View(nameof(Index), model);
    }

    [HttpPost("/runs/{id:int}/start")]
    public Task<IActionResult> Start(int id) => BackToPage(commands.StartAsync(id));

    [HttpPost("/runs/{id:int}/pause")]
    public Task<IActionResult> Pause(int id) => BackToPage(commands.PauseAsync(id));

    [HttpPost("/runs/{id:int}/resume")]
    public Task<IActionResult> Resume(int id) => BackToPage(commands.ResumeAsync(id));

    [HttpPost("/runs/{id:int}/cancel")]
    public Task<IActionResult> Cancel(int id) => BackToPage(commands.CancelAsync(id));

    [HttpPost("/runs/{id:int}/close")]
    public Task<IActionResult> Close(int id) => BackToPage(commands.CloseAsync(id));

    [HttpGet("/runs/{id:int}/reprint-count")]
    public async Task<IActionResult> ReprintCount(int id, [FromQuery] ReprintRequest request) =>
        Json(await reprints.CountAsync(id, request));

    [HttpPost("/runs/{id:int}/reprint")]
    public async Task<IActionResult> Reprint(int id, [FromForm] ReprintRequest request, string? q)
    {
        await reprints.ReprintAsync(id, request);
        return RedirectToAction(nameof(Index), new { q });
    }

    private async Task<IActionResult> BackToPage(Task command)
    {
        await command;
        return RedirectToAction(nameof(Index));
    }
}
