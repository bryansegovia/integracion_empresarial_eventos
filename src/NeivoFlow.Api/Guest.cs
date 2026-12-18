using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Net;

public static class GuestAccess
{
    public static Guid? VisitId(this ClaimsPrincipal principal) => principal.IsInRole("Guest") ? Guid.Parse(principal.FindFirstValue("visit")!) : null;
    public static object Credentials(Visit v, IConfiguration config)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["JWT_SECRET"]!));
        var jwt = new JwtSecurityToken("flow", "panel", [new(ClaimTypes.Name, "guest"), new(ClaimTypes.Role, "Guest"), new("visit", v.Id.ToString())], expires: v.Expires, signingCredentials: new(key, SecurityAlgorithms.HmacSha256));
        return new { token = new JwtSecurityTokenHandler().WriteToken(jwt), role = "Guest", username = "guest", expires = v.Expires, visit = v.Id };
    }
}
[ApiController, Route("api/v1/auth/guest")]
public class Guest(Store db, IConfiguration config) : ControllerBase
{
    [HttpPost, EnableRateLimiting("admission")]
    public async Task<IActionResult> Enter(CancellationToken ct)
    {
        if (config["Sandbox"] != "true" || Request.Headers["X-Panel"] != "1") return Forbid();
        // Only the frontend proxy is externally reachable. It replaces the client header.
        var address = HttpContext.Connection.RemoteIpAddress ?? IPAddress.Loopback;
        if (config["TrustedGateway"] == "true" && IPAddress.TryParse(Request.Headers["X-Real-IP"], out var client)) address = client;
        var network = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(config["JWT_SECRET"]!), address.MapToIPv6().GetAddressBytes()));
        var now = DateTime.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(847201)", ct);
        await db.Visits.Where(v => v.NextAdmission <= now).ExecuteDeleteAsync(ct);
        await db.Sessions.Where(s => s.Expires <= now).ExecuteDeleteAsync(ct);
        if (await db.Visits.AnyAsync(v => v.Network == network, ct) || await db.Visits.CountAsync(v => !v.Revoked && v.Expires > now, ct) >= 10) return StatusCode(429);
        var visit = new Visit { Network = network, Expires = now.AddMinutes(20), NextAdmission = now.AddMinutes(20).AddDays(1) };
        var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        db.Visits.Add(visit);
        db.Sessions.Add(new() { Id = Auth.Hash(secret), UserId = "guest/" + visit.Id, Expires = visit.Expires });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        Response.Cookies.Append("session", secret, new() { HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = "/api/v1/auth", Expires = visit.Expires });
        return Ok(GuestAccess.Credentials(visit, config));
    }
}
