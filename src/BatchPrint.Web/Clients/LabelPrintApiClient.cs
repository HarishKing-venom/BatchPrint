using System.Net;
using BatchPrint.Web.Options;
using Microsoft.Extensions.Options;

namespace BatchPrint.Web.Clients;

/// <summary>Typed HttpClient; base address and timeout are set in Program.cs. No retries: the Print API retries internally.</summary>
public sealed class LabelPrintApiClient(HttpClient http, IOptionsMonitor<LabelPrintApiOptions> options, ILogger<LabelPrintApiClient> log)
    : ILabelPrintApiClient
{
    public async Task<LabelPrintSubmitResult> SubmitAsync(LabelPrintJobRequest job, Guid idempotencyKey, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, options.CurrentValue.SubmitPath) { Content = JsonContent.Create(job) };
            request.Headers.Add("Idempotency-Key", idempotencyKey.ToString());
            await request.Content.LoadIntoBufferAsync(ct);   // send Content-Length, not a chunked body (some proxies refuse those)
            using var response = await http.SendAsync(request, ct);
            var code = (int)response.StatusCode;

            if (response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadFromJsonAsync<LabelPrintJobSubmitResponse>(ct);
                return string.IsNullOrWhiteSpace(body?.AckId)
                    ? new(SubmitOutcome.NotAcknowledged, null, body?.Status, $"HTTP {code} without an ackId.")
                    : new(SubmitOutcome.Accepted, body.AckId, body.Status, null);
            }

            var error = $"HTTP {code}: {await ReadErrorAsync(response, ct)}";
            var rejected = code is >= 400 and < 500
                && response.StatusCode is not (HttpStatusCode.TooManyRequests or HttpStatusCode.RequestTimeout);
            return new(rejected ? SubmitOutcome.Rejected : SubmitOutcome.NotAcknowledged, null, null, error);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "Print API POST got no answer (Idempotency-Key {IdempotencyKey}).", idempotencyKey);
            var error = ex is TaskCanceledException ? $"No answer within {http.Timeout.TotalSeconds:0} s." : ex.Message;
            return new(SubmitOutcome.NotAcknowledged, null, null, error);
        }
    }

    public async Task<LabelPrintStatusResult> GetStatusAsync(string ackId, CancellationToken ct)
    {
        var o = options.CurrentValue;
        try
        {
            using var response = await http.GetAsync(o.StatusPathTemplate.Replace("{ackId}", Uri.EscapeDataString(ackId)), ct);
            if (!response.IsSuccessStatusCode)
                return NoAnswer($"HTTP {(int)response.StatusCode}");

            var body = await response.Content.ReadFromJsonAsync<LabelPrintJobStatusResponse>(ct);
            var status = body?.Status;
            if (o.CompletedStatuses.Contains(status, StringComparer.OrdinalIgnoreCase))
                return new(JobCheckState.Completed, status, null);
            if (o.FailedStatuses.Contains(status, StringComparer.OrdinalIgnoreCase))
                return new(JobCheckState.Failed, status, body?.Error ?? $"Print API status: {status}");
            return new(JobCheckState.InProgress, status, null);   // includes unrecognised values
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            return NoAnswer(ex is TaskCanceledException ? "timeout" : ex.Message);
        }

        // A failed GET changes nothing: the job is simply asked again on the next pass.
        LabelPrintStatusResult NoAnswer(string reason)
        {
            log.LogWarning("Print API status check for {AckId} got no answer: {Reason}", ackId, reason);
            return new(JobCheckState.NoAnswer, null, reason);
        }
    }

    private static async Task<string> ReadErrorAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var text = await response.Content.ReadAsStringAsync(ct);
        return text.Length > 500 ? text[..500] : text;
    }
}
