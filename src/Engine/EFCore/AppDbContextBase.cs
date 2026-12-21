using DomainEssentials.Core.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Engine.EFCore;

public abstract class AppDbContextBase(DbContextOptions options, string schema) : DbContext(options)
{
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        OnBeforeSaving();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        OnBeforeSaving();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(schema);
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.ConfigureWarnings(warnings => { warnings.Log(RelationalEventId.PendingModelChangesWarning); });
        base.OnConfiguring(optionsBuilder);
    }

    protected void OnBeforeSaving()
    {
        MarkOwningAggregateRootsModified();

        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries<IAudit>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.CreatedAt = now;
                    entry.Entity.Version = 1;
                    break;
                case EntityState.Modified:
                    entry.Entity.LastModified = now;
                    entry.Entity.Version++;
                    break;
            }
        }
    }

    private void MarkOwningAggregateRootsModified()
    {
        // A child mutation must participate in its root's optimistic concurrency
        // check. Use one snapshot so traversing the graph does not trigger a new
        // EF DetectChanges for each foreign key.
        var entries = ChangeTracker.Entries().ToArray();
        var tracked = entries.ToLookup(e => e.Metadata);
        var visited = new HashSet<object>(ReferenceEqualityComparer.Instance);
        foreach (var entry in entries)
            if (entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                MarkOwningRoot(entry);

        void MarkOwningRoot(EntityEntry entry)
        {
            if (!visited.Add(entry.Entity) || entry.Entity is IAggregateRoot) return;

            foreach (var fk in entry.Metadata.GetForeignKeys())
            {
                var values = entry.State == EntityState.Deleted ? entry.OriginalValues : entry.CurrentValues;
                var keys = fk.Properties.Select(p => values[p]).ToArray();
                if (keys.Any(v => v is null)) continue;

                var principal = tracked[fk.PrincipalEntityType].FirstOrDefault(candidate =>
                    fk.PrincipalKey.Properties.Select(p => candidate.CurrentValues[p]).SequenceEqual(keys));
                if (principal is null) continue;
                if (principal.Entity is IAggregateRoot and IAudit)
                {
                    if (principal.State == EntityState.Unchanged)
                        principal.Property(nameof(IAudit.Version)).IsModified = true;
                }
                else MarkOwningRoot(principal);
            }
        }
    }
}
