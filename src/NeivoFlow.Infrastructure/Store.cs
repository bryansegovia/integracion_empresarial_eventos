using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
public class Store(DbContextOptions<Store> options) : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<Visit> Visits => Set<Visit>();
    public DbSet<Received> Events => Set<Received>();
    public DbSet<Delivery> Jobs => Set<Delivery>();
    public DbSet<Attempt> Attempts => Set<Attempt>();
    public DbSet<Outbox> Messages => Set<Outbox>();
    public DbSet<Run> Runs => Set<Run>();
    public DbSet<Audit> Logs => Set<Audit>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<Effect> Effects => Set<Effect>();
    public DbSet<Destination> Services => Set<Destination>();
    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.Entity<Visit>().HasIndex(v => v.Network).IsUnique();
        b.Entity<Run>().HasIndex(r => r.VisitId);
        b.Entity<Run>().Property(r => r.Priority).HasDefaultValue("mixed");
        b.Entity<Run>().Property(r => r.EventType).HasDefaultValue("order.created");
        b.Entity<Run>().Property(r => r.Rate).HasDefaultValue(12);
        b.Entity<Received>().HasIndex(e => new { e.Source, e.EventId }).IsUnique();
        b.Entity<Received>().HasIndex(e => e.Created);
        b.Entity<Received>().HasIndex(e => e.RunId);
        b.Entity<Delivery>().HasIndex(j => new { j.ReceivedId, j.Service }).IsUnique();
        b.Entity<Outbox>().HasIndex(m => m.Due).HasFilter("\"Sent\" IS NULL");
        b.Entity<Destination>().HasData(new[] { "Inventory", "Billing", "Logistics" }.Select(s => new Destination { Id = s, Target = s, Types = new[] { "order.created", "order.cancelled", "inventory.updated", "invoice.requested", "shipment.requested" }.Where(t => Routing.Targets(t).Contains(s)).ToArray() }));
    }
}
