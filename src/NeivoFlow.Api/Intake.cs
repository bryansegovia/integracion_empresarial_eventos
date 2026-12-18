using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System.Security.Cryptography;
using Npgsql;
[ApiController, Route("api/v1/events")]
public class Intake(Store db, IConfiguration config) : ControllerBase
{
    [HttpPost, RequestSizeLimit(65536)]
    public async Task<IActionResult> Accept(Envelope e, CancellationToken ct)
    {
        Guid? run = null;
        if (e.Source == "sandbox")
        {
            if (config["Sandbox"] != "true" || !Request.Headers.TryGetValue("X-Generator", out var token) || config["GENERATOR_HASH"] != Auth.Hash(token.ToString()) || !Guid.TryParse(Request.Headers["X-Run"], out var id) || !await db.Runs.AnyAsync(r => r.Id == id && !r.Generated && !r.Cancelled, ct) || e.Source != "sandbox") return Forbid();
            run = id;
        }
        else if (e.Source != "ecommerce" || !Request.Headers.TryGetValue("X-Api-Key", out var key) || !CryptographicOperations.FixedTimeEquals(Convert.FromHexString(Auth.Hash(key.ToString())), Convert.FromHexString(config["API_HASH"]!))) return Unauthorized();
        var hash = Routing.Validate(e);
        if (hash == null) return BadRequest();
        var row = new Received { Source = e.Source, EventId = e.EventId, EventType = e.EventType, Hash = hash, RunId = run, Body = JsonSerializer.Serialize(e, JsonSerializerOptions.Web), Priority = e.Priority, CorrelationId = e.CorrelationId };
        var targets = await db.Services.Where(s => s.Types.Contains(e.EventType)).Select(s => s.Id).ToArrayAsync(ct);
        if (targets.Length == 0 && !await db.Events.AnyAsync(x => x.Source == e.Source && x.EventId == e.EventId, ct)) return UnprocessableEntity();
        foreach (var service in targets)
        {
            var job = new Delivery { Service = service };
            row.Jobs.Add(job);
            db.Messages.Add(new() { Job = job.Id, Priority = e.Priority });
        }
        db.Events.Add(row);
        try
        {
            await db.SaveChangesAsync(ct);
            Telemetry.Received.Add(1); return Accepted(new { row.Id, row.State });
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505" })
        {
            db.ChangeTracker.Clear();
            var q = db.Events.Where(x => x.Source == e.Source && x.EventId == e.EventId);
            var existing = await q.Include(x => x.Jobs).SingleAsync(ct);
            if (existing.Hash != hash) return Conflict();
            await q.ExecuteUpdateAsync(s => s.SetProperty(x => x.Duplicates, x => x.Duplicates + 1), ct);
            Telemetry.Duplicates.Add(1); return Ok(new { existing.Id, existing.State });
        }
    }
}
