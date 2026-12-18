using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.SignalR;
using OpenTelemetry.Trace;
using System.Text;
if (args is ["probe"])
{
    using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try { using var response = await client.GetAsync("http://localhost:8080/health/ready"); Environment.ExitCode = response.IsSuccessStatusCode ? 0 : 1; }
    catch { Environment.ExitCode = 1; }
    return;
}
var b = WebApplication.CreateBuilder(args);
var c = b.Configuration;
b.Services.AddFlowTelemetry(b.Configuration, "NeivoFlow.Api");
b.Services.AddDbContext<Store>(o => o.UseNpgsql(c["DB"]));
b.Services.AddIdentityCore<IdentityUser>().AddRoles<IdentityRole>().AddEntityFrameworkStores<Store>();
b.Services.AddControllers().AddJsonOptions(o => o.JsonSerializerOptions.UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow);
b.Services.AddProblemDetails();
b.Services.AddOpenApi();
b.Services.AddSignalR();
b.Services.AddHttpClient("probe", client => client.BaseAddress = new Uri(c["Simulator"]!)).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
b.Services.AddOpenTelemetry().WithTracing(t => t.AddAspNetCoreInstrumentation());
b.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.AddFixedWindowLimiter("admission", l => { l.PermitLimit = 30; l.Window = TimeSpan.FromMinutes(1); });
    o.AddFixedWindowLimiter("login", l => { l.PermitLimit = 20; l.Window = TimeSpan.FromMinutes(1); });
});
b.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            if (context.Principal!.VisitId() is Guid id)
            {
                var db = context.HttpContext.RequestServices.GetRequiredService<Store>();
                if (!await db.Visits.AnyAsync(v => v.Id == id && !v.Revoked && v.Expires > DateTime.UtcNow, context.HttpContext.RequestAborted)) context.Fail("Guest session ended");
            }
        }
    };
    o.TokenValidationParameters = new() { ValidIssuer = "flow", ValidAudience = "panel", IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(c["JWT_SECRET"]!)), ClockSkew = TimeSpan.Zero };
});
b.Services.AddAuthorization();
b.Services.AddHostedService<Updates>();

var app = b.Build();
await using (var scope = app.Services.CreateAsyncScope())
{
    var sp = scope.ServiceProvider;
    var db = sp.GetRequiredService<Store>();
    for (int attempt = 0; attempt < 20 && !await db.Database.CanConnectAsync(); attempt++) await Task.Delay(1500);
    if (args.Contains("migrate") || c["TestMigration"] == "true") await db.Database.MigrateAsync();
    if (args.Contains("migrate")) return;
    var roles = sp.GetRequiredService<RoleManager<IdentityRole>>();
    var users = sp.GetRequiredService<UserManager<IdentityUser>>();
    foreach (var (name, role) in new[] { ("admin", "Administrator"), ("operator", "Operator"), ("viewer", "Viewer") })
    {
        if (!await roles.RoleExistsAsync(role)) await roles.CreateAsync(new(role));
        var password = c[name.ToUpperInvariant() + "_PASSWORD"];
        if (password == null || await users.FindByNameAsync(name) != null) continue;
        var u = new IdentityUser(name);
        if (!(await users.CreateAsync(u, password)).Succeeded || !(await users.AddToRoleAsync(u, role)).Succeeded) throw new InvalidOperationException("Identity initialization failed");
    }
}
app.UseExceptionHandler();
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["X-Frame-Options"] = "DENY";
    await next();
});
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHub<EventsHub>("/hubs/events", o => o.CloseOnAuthenticationExpiration = true).RequireAuthorization();
app.MapGet("/health/live", () => Results.Ok());
app.MapGet("/health/ready", async (Store db) => await db.Database.CanConnectAsync() ? Results.Ok() : Results.StatusCode(503));
if (c["Sandbox"] == "true") app.MapOpenApi();
app.Run();
public class ApiMarker { }
public class EventsHub : Hub { }
