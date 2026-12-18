using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

[ApiController, Authorize, Route("api/v1")]
public class Operations(Store db, IConfiguration config) : ControllerBase
{
    const string Write = "Administrator,Operator";
    static readonly string[] Scenarios = ["Normal", "Transient", "Permanent", "Duplicate", "LostResponse", "Slow", "RateLimit", "Poison", "Conflict"];
    Guid? Visit => User.VisitId();
    IQueryable<Run> VisibleRuns => Visit is Guid visit ? db.Runs.Where(r => r.VisitId == visit) : db.Runs;
    IQueryable<Received> Rows
    {
        get
        {
            var q = db.Events.AsNoTracking().Include(e => e.Jobs);
            return Visit == null ? q : q.Where(e => VisibleRuns.Any(r => r.Id == e.RunId));
        }
    }
    static object Row(Received e) => new { e.Id, e.EventId, e.EventType, e.Source, e.Priority, e.Created, e.State, e.CorrelationId, e.Duplicates };
    [HttpGet("events"), HttpGet("dead-letter")]
    public async Task<object> List(CancellationToken ct, string search = "", int page = 1, string? priority = null, string? state = null, int? minutes = null, string? eventType = null)
    {
        var q = Rows;
        if (minutes.HasValue) { var since = DateTime.UtcNow.AddMinutes(-Math.Clamp(minutes.Value, 15, 1440)); q = q.Where(e => e.Created >= since); }
        if (state == "Duplicates") q = q.Where(e => e.Duplicates > 0);
        else if (state == "Completed") q = q.Where(e => e.Jobs.All(j => j.State == "Completed"));
        else if (state == "Active") q = q.Where(e => e.Jobs.Any(j => j.State != "Completed" && j.State != "DeadLetter"));
        else if (state == "DeadLetter") q = q.Where(e => e.Jobs.Any(j => j.State == "DeadLetter") && e.Jobs.All(j => j.State == "Completed" || j.State == "DeadLetter"));
        else if (state == "Pending") q = q.Where(e => e.Jobs.Any(j => j.State == "Pending") && !e.Jobs.Any(j => j.State == "Processing" || j.State == "Retrying"));
        else if (state == "Retrying") q = q.Where(e => e.Jobs.Any(j => j.State == "Retrying") && !e.Jobs.Any(j => j.State == "Processing"));
        else if (state != null) q = q.Where(e => e.Jobs.Any(j => j.State == state));
        if (Request.Path.Value!.EndsWith("dead-letter")) q = q.Where(e => e.Jobs.Any(j => j.State == "DeadLetter"));
        if (!string.IsNullOrEmpty(search)) q = q.Where(e => e.EventId.Contains(search) || e.CorrelationId.Contains(search) || e.EventType.Contains(search));
        if (eventType != null) q = q.Where(e => e.EventType == eventType);
        if (priority != null) q = q.Where(e => e.Priority == priority);
        return (await q.OrderByDescending(e => e.Created).Skip((Math.Clamp(page, 1, 100000) - 1) * 20).Take(20).ToListAsync(ct)).Select(Row);
    }
    [HttpGet("events/{id:guid}"), HttpGet("dead-letter/{id:guid}"), HttpGet("events/{id:guid}/{part:regex(^(executions|attempts)$)}")]
    public async Task<IActionResult> Detail(Guid id, CancellationToken ct, string? part = null)
    {
        var e = await Rows.Include(x => x.Jobs).ThenInclude(j => j.Attempts).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (e == null) return NotFound();
        var attempts = e.Jobs.SelectMany(j => j.Attempts.Select(a => new { j.Service, a.Code, a.At, a.Ms, a.Generation })).OrderBy(a => a.At);
        var jobs = e.Jobs.Select(j => new { j.Id, j.Service, j.State, j.Tries, j.Generation, j.Finished });
        if (part == "attempts") return Ok(attempts);
        if (part == "executions") return Ok(jobs);
        return Ok(new { item = Row(e), jobs, attempts, body = JsonSerializer.Deserialize<JsonElement>(e.Body) });
    }
    [HttpPost("dead-letter/reprocess-batch"), Authorize(Roles = Write)]
    public async Task<IActionResult> Batch([FromBody] Guid[] ids, CancellationToken ct)
    {
        if (ids.Length is < 1 or > 50) return BadRequest();
        var skipped = new List<Guid>();
        foreach (var id in ids.Distinct()) if (await Reprocess(id, ct) is not AcceptedResult) skipped.Add(id);
        return Accepted(new { reprocessed = ids.Distinct().Count() - skipped.Count, skipped });
    }
    [HttpPost("dead-letter/{id:guid}/reprocess"), Authorize(Roles = Write)]
    public async Task<IActionResult> Reprocess(Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var e = await db.Events.FromSqlInterpolated($"""SELECT * FROM "Events" WHERE "Id"={id} FOR UPDATE""").SingleOrDefaultAsync(ct);
        if (e == null) return NotFound();
        var failed = await db.Jobs.Where(j => j.ReceivedId == id && j.State == "DeadLetter").ToListAsync(ct);
        if (failed.Count == 0) return Conflict();
        foreach (var j in failed) { j.Replay(); db.Messages.Add(new() { Job = j.Id, Priority = e.Priority }); }
        db.Logs.Add(new() { Action = $"{User.Identity!.Name} replayed {id}" });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return Accepted(new { id });
    }
    [HttpGet("dashboard/summary"), HttpGet("dashboard/throughput"), HttpGet("dashboard/latency"), HttpGet("dashboard/errors"), HttpGet("simulations/{id:guid}/results")]
    public async Task<IActionResult> Summary(CancellationToken ct, Guid? id = null, int minutes = 60)
    {
        minutes = Math.Clamp(minutes, 15, 1440);
        var now = DateTime.UtcNow;
        var start = now.AddMinutes(-minutes);
        var run = id == null ? null : await VisibleRuns.SingleOrDefaultAsync(r => r.Id == id, ct);
        if (id != null && run == null) return NotFound();
        var rows = await Rows.Where(e => id != null ? e.RunId == id : e.Created >= start).OrderByDescending(e => e.Created).ToListAsync(ct);
        int Count(string s) => rows.Count(e => e.State == s);
        var latencies = rows.Where(e => e.State == "Completed").Select(e => (e.Jobs.Max(j => j.Finished)!.Value - e.Created).TotalMilliseconds).Order().ToArray();
        double? Percent(double p) => latencies.Length == 0 ? null : Math.Round(latencies[(int)Math.Ceiling(latencies.Length * p) - 1]);
        var step = TimeSpan.FromMinutes(minutes / 15d);
        var points = Enumerable.Range(0, 15).Select(i =>
        {
            var at = start + step * i;
            var bucket = rows.Where(e => e.Created >= at && e.Created < at + step).ToArray();
            var completed = bucket.Count(e => e.State == "Completed");
            var failed = bucket.Count(e => e.State == "DeadLetter");
            return new { at, count = bucket.Length, completed, failed, active = bucket.Length - completed - failed };
        }).ToArray();
        var previous = id == null ? await Rows.CountAsync(e => e.Created >= start.AddMinutes(-minutes) && e.Created < start, ct) : 0;
        var end = run != null && run.Generated && rows.All(e => e.State is "Completed" or "DeadLetter") ? rows.SelectMany(e => e.Jobs).Max(j => j.Finished) ?? now : now;
        var durationMs = Math.Max(1, (end - (run?.Created ?? start)).TotalMilliseconds);
        return Ok(new { durationMs = Math.Round(durationMs), throughput = Math.Round(rows.Count * 1000 / durationMs, 2), averageMs = latencies.Length == 0 ? (double?)null : Math.Round(latencies.Average()), accepted = rows.Count, duplicates = rows.Sum(e => e.Duplicates), completed = Count("Completed"), processing = Count("Processing"), pending = Count("Pending"), retrying = Count("Retrying"), deadLetter = Count("DeadLetter"), operations = await db.Effects.CountAsync(x => id != null ? x.RunId == id : Rows.Any(e => e.Created >= start && e.Jobs.Any(j => j.Id == x.Id)), ct), rejected = run?.Rejected, generated = run?.Generated, cancelled = run?.Cancelled, p50 = Percent(.5), p95 = Percent(.95), p99 = Percent(.99), previous, points, events = rows.Take(id == null ? 6 : 100).Select(Row) });
    }
    [HttpGet("simulations/scenarios")] public object Options() => Scenarios;
    [HttpGet("simulations")] public Task<object[]> History(CancellationToken ct) => VisibleRuns.OrderByDescending(r => r.Created).Take(30).Select(r => (object)new { r.Id, r.Scenario, r.Count, r.Created, r.Cancelled, r.Generated }).ToArrayAsync(ct);
    [HttpGet("simulations/{id:guid}")] public async Task<IActionResult> RunById(Guid id, CancellationToken ct) => await VisibleRuns.SingleOrDefaultAsync(r => r.Id == id, ct) is Run r ? Ok(new { r.Id, r.Scenario, r.Count, r.Created, r.Cancelled, r.Generated }) : NotFound();
    [HttpGet("simulations/{id:guid}/events")] public async Task<object> RunEvents(Guid id, CancellationToken ct) => (await Rows.Where(e => e.RunId == id).ToListAsync(ct)).Select(Row);
    [HttpPost("simulations"), Authorize(Roles = Write + ",Guest")]
    public async Task<IActionResult> Generate(Simulation input, CancellationToken ct)
    {
        if (config["Sandbox"] != "true") return Forbid();
        var sampleFailure = input is { Scenario: "Permanent", EventType: "invoice.requested", Count: 1, Rate: <= 12 };
        if (Visit != null && !sampleFailure && (input.Scenario is not ("Normal" or "Duplicate" or "Transient") || input.Count > 3 || input.EventType != "order.created" || input.Rate > 12)) return Forbid();
        if (input.Count is < 1 or > 10000 || (input.Count > 100 && !User.IsInRole("Administrator")) || input.Rate is < 1 or > 100 || input.Priority is not ("normal" or "high" or "mixed") || Routing.Targets(input.EventType).Length == 0 || !Scenarios.Contains(input.Scenario)) return BadRequest();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(847202)", ct);
        if (Visit != null && await VisibleRuns.CountAsync(ct) >= 3) return StatusCode(429);
        if (await db.Runs.CountAsync(r => !r.Generated && !r.Cancelled, ct) >= 12) return StatusCode(429);
        var run = new Run { VisitId = Visit, Scenario = input.Scenario, Count = input.Count, EventType = input.EventType, Priority = input.Priority, Rate = input.Rate };
        db.Runs.Add(run);
        db.Logs.Add(new() { VisitId = Visit, Action = $"{User.Identity!.Name} started {input.Scenario} ({input.Count})" });
        await db.SaveChangesAsync(ct);

        await transaction.CommitAsync(ct); return Accepted(new { run.Id });
    }
    [HttpPost("simulations/{id:guid}/cancel"), Authorize(Roles = Write)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct) => await db.Runs.Where(r => r.Id == id && !r.Generated).ExecuteUpdateAsync(s => s.SetProperty(r => r.Cancelled, true), ct) == 1 ? Ok(new { id }) : Conflict();
    [HttpGet("integrations")] public async Task<object> Services(CancellationToken ct) => await db.Services.OrderBy(s => s.Id).Select(s => new { s.Id, s.Enabled, s.Target, s.TimeoutMs, s.Types, completed = db.Jobs.Count(j => j.Service == s.Id && j.State == "Completed"), failed = db.Jobs.Count(j => j.Service == s.Id && j.State == "DeadLetter") }).ToListAsync(ct);
    [HttpPatch("integrations/{service}/status"), Authorize(Roles = "Administrator")]
    public async Task<IActionResult> Set(string service, [FromBody] bool enabled, CancellationToken ct)
    {
        var s = await db.Services.FindAsync([service], ct);
        if (s == null) return NotFound();
        s.Enabled = enabled;
        db.Logs.Add(new() { Action = $"{User.Identity!.Name} set {service} enabled={enabled}" });
        await db.SaveChangesAsync(ct); return Ok(new { s.Id, s.Enabled });
    }
    [HttpGet("audit-logs")] public async Task<object> Logs(CancellationToken ct) => await db.Logs.Where(x => Visit == null || x.VisitId == Visit).OrderByDescending(x => x.At).Take(100).Select(x => new { x.At, x.Action }).ToListAsync(ct);
    [HttpGet("queues"), HttpGet("queues/metrics")]
    public async Task<object> Queues(CancellationToken ct)
    {
        var result = new List<object>();
        var depths = await QueueDepth.Read(config, ct);
        foreach (var p in new[] { "high", "normal", "dead" })
        {
            var q = db.Messages.Where(m => m.Priority == p);
            result.Add(new { priority = p, ready = depths.GetValueOrDefault(p), waiting = await q.CountAsync(m => m.Sent == null, ct), published = await q.CountAsync(m => m.Sent != null, ct), handled = await q.CountAsync(m => m.Done != null, ct) });
        }
        return result;
    }
}
