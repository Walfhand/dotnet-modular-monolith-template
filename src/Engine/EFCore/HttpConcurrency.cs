using System.Globalization;
using DomainEssentials.Core.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Primitives;

namespace Engine.EFCore;

public sealed class IfMatchHeaderInvalidException() : Exception("Invalid If-Match header.");

public sealed class IfMatchConcurrencyInterceptor(IHttpContextAccessor httpContextAccessor) : SaveChangesInterceptor
{
    public static bool TryParseIfMatch(StringValues headerValues, out long? expectedVersion)
    {
        expectedVersion = null;
        if (headerValues.Count == 0) return true;

        var raw = headerValues.ToString().Trim();
        if (raw.Length == 0 || raw == "*") return true;

        if (raw.StartsWith("W/", StringComparison.Ordinal))
        {
            raw = raw[2..];
            if (raw.Length < 2 || raw[0] != '"' || raw[^1] != '"') return false;
        }
        if (raw.Length >= 2 && raw[0] == '"' && raw[^1] == '"') raw = raw[1..^1];

        if (!long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed))
            return false;

        expectedVersion = parsed;
        return true;
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ApplyExpectedVersion(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        ApplyExpectedVersion(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        if (result > 0) WriteCommittedETag(eventData.Context);
        return base.SavedChanges(eventData, result);
    }

    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        if (result > 0) WriteCommittedETag(eventData.Context);
        return base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    private void ApplyExpectedVersion(DbContext? dbContext)
    {
        var httpContext = httpContextAccessor.HttpContext;
        if (dbContext is null || httpContext is null
            || HttpMethods.IsGet(httpContext.Request.Method)
            || HttpMethods.IsHead(httpContext.Request.Method)
            || httpContext.Response.Headers.ETag.Count > 0)
            return;

        var condition = httpContext.Request.Headers.IfMatch;
        if (condition.Count == 0) return;
        var targets = TargetRoots(dbContext, httpContext, beforeSave: true);
        if (targets.Length == 0) return;

        if (!TryParseIfMatch(condition, out var expectedVersion))
            throw new IfMatchHeaderInvalidException();
        if (expectedVersion is null) return;

        foreach (var entry in targets)
        {
            // Validate against the loaded version as well as EF's UPDATE/DELETE
            // predicate. Replacing the original version with a future value
            // could let a concurrent write satisfy a stale client's request.
            if (entry.State == EntityState.Added ||
                !expectedVersion.Value.Equals(entry.Property(nameof(IAudit.Version)).OriginalValue))
                throw new DbUpdateConcurrencyException("Precondition failed for the target aggregate root.");
        }
    }

    private void WriteCommittedETag(DbContext? dbContext)
    {
        var httpContext = httpContextAccessor.HttpContext;
        if (dbContext is null || httpContext is null || httpContext.Response.HasStarted ||
            HttpMethods.IsGet(httpContext.Request.Method) || HttpMethods.IsHead(httpContext.Request.Method))
            return;

        var versions = TargetRoots(dbContext, httpContext, beforeSave: false)
            .Select(entry => ((IAudit)entry.Entity).Version)
            .Distinct()
            .ToArray();

        if (versions.Length == 1)
            httpContext.Response.Headers.ETag = $"\"{versions[0]}\"";
    }

    private static EntityEntry[] TargetRoots(DbContext dbContext, HttpContext httpContext, bool beforeSave)
    {
        // For nested routes, the rightmost route ID matching a tracked root
        // identifies the resource. Child IDs are not aggregate validators.
        var roots = dbContext.ChangeTracker.Entries()
            .Where(e => e.Entity is IAggregateRoot and IAudit)
            .ToArray();
        foreach (var id in GetRouteIds(httpContext).AsEnumerable().Reverse())
        {
            var matches = roots.Where(e => TryGetKeyGuid(e, out var key) && key == id).ToArray();
            if (matches.Length > 0) return matches;
        }

        if (beforeSave && roots.Any(e => e.State != EntityState.Added))
            roots = roots.Where(e => e.State != EntityState.Added).ToArray();
        return roots.Length == 1 ? roots : [];
    }

    private static List<Guid> GetRouteIds(HttpContext httpContext)
    {
        var routeIds = new List<Guid>();
        var routeValues = httpContext.Request.RouteValues;

        if (httpContext.GetEndpoint() is RouteEndpoint endpoint)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var parameter in endpoint.RoutePattern.Parameters)
                if (seen.Add(parameter.Name)
                    && routeValues.TryGetValue(parameter.Name, out var value)
                    && Guid.TryParse(value?.ToString(), out var id))
                    routeIds.Add(id);
            return routeIds;
        }

        foreach (var value in routeValues.Values)
            if (Guid.TryParse(value?.ToString(), out var id))
                routeIds.Add(id);

        return routeIds;
    }

    private static bool TryGetKeyGuid(EntityEntry entry, out Guid id)
    {
        var pk = entry.Metadata.FindPrimaryKey();
        if (pk is not null)
        {
            foreach (var prop in pk.Properties)
            {
                var value = entry.CurrentValues[prop];
                if (value is null) continue;
                var converter = prop.GetValueConverter() ?? prop.FindTypeMapping()?.Converter;
                if ((converter is null ? value : converter.ConvertToProvider(value)) is Guid guid)
                {
                    id = guid;
                    return true;
                }
            }
        }

        id = Guid.Empty;
        return false;
    }
}
