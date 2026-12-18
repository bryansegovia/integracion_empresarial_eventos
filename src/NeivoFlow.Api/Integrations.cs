using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
[ApiController, Authorize, Route("api/v1/integrations")]
public class Integrations(Store db, IHttpClientFactory clients) : ControllerBase
{
    public record Configuration(string Id, string Target, int TimeoutMs, string[] Types);
    [HttpGet("{id}")]
    public async Task<IActionResult> Get(string id, CancellationToken ct)
    {
        var d = await db.Services.FindAsync([id], ct);
        return d == null ? NotFound() : Ok(new Configuration(d.Id, d.Target, d.TimeoutMs, d.Types));
    }
    [HttpPost, Authorize(Roles = "Administrator")]
    public Task<IActionResult> Create(Configuration input, CancellationToken ct) => Save(input, null, ct);
    [HttpPut("{id}"), Authorize(Roles = "Administrator")]
    public Task<IActionResult> Edit(string id, Configuration input, CancellationToken ct) => Save(input, id, ct);
    async Task<IActionResult> Save(Configuration input, string? id, CancellationToken ct)
    {
        if (input.Id.Length is < 2 or > 40 || input.Id.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-') ||
        input.Target is not ("Inventory" or "Billing" or "Logistics") || input.TimeoutMs is < 250 or > 6000 ||
        input.Types.Length is < 1 or > 5 || input.Types.Any(t => Routing.Targets(t).Length == 0)) return BadRequest();
        var existing = await db.Services.FindAsync([input.Id], ct);
        if (id == null && existing != null) return Conflict();
        if (id != null && existing == null) return NotFound();
        if (id != null && (id != input.Id || existing!.Target != input.Target)) return BadRequest();
        var item = existing ?? new Destination { Id = input.Id, Target = input.Target };
        if (existing == null) db.Services.Add(item);
        item.TimeoutMs = input.TimeoutMs;
        item.Types = input.Types.Distinct().ToArray();
        db.Logs.Add(new() { Action = $"{User.Identity!.Name} configured {input.Id}" });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505" }) { return Conflict(); }
        return existing == null ? CreatedAtAction(nameof(Get), new { id = item.Id }, input) : Ok(input);
    }
    [HttpPost("{id}/test"), Authorize(Roles = "Administrator")]
    public async Task<IActionResult> Test(string id, CancellationToken ct)
    {
        var item = await db.Services.FindAsync([id], ct);
        if (item == null) return NotFound();
        using var client = clients.CreateClient("probe");
        client.Timeout = TimeSpan.FromMilliseconds(item.TimeoutMs);
        try
        {
            using var result = await client.GetAsync("health/live", ct);
            return result.IsSuccessStatusCode ? Ok(new { reachable = true }) : StatusCode(503);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException) { return StatusCode(503); }
    }
}
