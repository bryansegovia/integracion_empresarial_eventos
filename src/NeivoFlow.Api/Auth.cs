using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.IdentityModel.Tokens.Jwt;
[ApiController, Route("api/v1/auth")]
public class Auth(Store db, UserManager<IdentityUser> users, IConfiguration config) : ControllerBase
{
    public record Login(string Username, string Password);
    public static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    [HttpPost("login"), EnableRateLimiting("login")]
    public async Task<IActionResult> SignIn(Login input)
    {
        var user = await users.FindByNameAsync(input.Username);
        if (user == null || !await users.CheckPasswordAsync(user, input.Password)) return Unauthorized();
        return await Issue(user);
    }
    async Task<IActionResult> Issue(IdentityUser user)
    {
        var role = (await users.GetRolesAsync(user)).Single();
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["JWT_SECRET"]!));
        var jwt = new JwtSecurityToken("flow", "panel", [new(ClaimTypes.Name, user.UserName!), new(ClaimTypes.Role, role)], expires: DateTime.UtcNow.AddMinutes(10), signingCredentials: new(key, SecurityAlgorithms.HmacSha256));
        var refresh = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        db.Sessions.Add(new() { Id = Hash(refresh), UserId = user.Id, Expires = DateTime.UtcNow.AddHours(8) });
        db.Logs.Add(new() { Action = "Session issued for " + user.UserName });
        await db.SaveChangesAsync();
        Response.Cookies.Append("session", refresh, new() { HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = "/api/v1/auth" });
        return Ok(new { token = new JwtSecurityTokenHandler().WriteToken(jwt), role, username = user.UserName });
    }
    [HttpPost("refresh"), HttpPost("logout")]
    public async Task<IActionResult> Rotate()
    {
        if (Request.Headers["X-Panel"] != "1" || !Request.Cookies.TryGetValue("session", out var cookie)) return Unauthorized();
        var id = Hash(cookie);
        var q = db.Sessions.Where(x => x.Id == id && x.Expires > DateTime.UtcNow);
        var session = await q.AsNoTracking().SingleOrDefaultAsync();
        if (session == null) return Unauthorized();
        if (session.UserId.StartsWith("guest/"))
        {
            var visit = await db.Visits.FindAsync(Guid.Parse(session.UserId[6..]));
            if (visit == null || visit.Revoked || visit.Expires <= DateTime.UtcNow) return Unauthorized();
            if (Request.Path.Value!.EndsWith("refresh")) return Ok(GuestAccess.Credentials(visit, config));
            visit.Revoked = true;
            await db.SaveChangesAsync();
        }
        if (await q.ExecuteDeleteAsync() != 1) return Unauthorized();
        if (Request.Path.Value!.EndsWith("logout")) { Response.Cookies.Delete("session", new() { Path = "/api/v1/auth", Secure = true }); return Ok(new { }); }
        return await Issue((await users.FindByIdAsync(session.UserId))!);
    }
    [Authorize, HttpGet("me")] public object Me() => new { username = User.Identity!.Name, role = User.FindFirstValue(ClaimTypes.Role) };
}
