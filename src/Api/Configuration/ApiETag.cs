using Microsoft.AspNetCore.Http.HttpResults;

namespace Api.Configuration;

public sealed record Versioned<T>(T Value, long Version);

public static class ApiETag
{
    public static Ok<T> Ok<T>(HttpContext context, Versioned<T> result)
    {
        context.Response.Headers.ETag = $"\"{result.Version}\"";
        return TypedResults.Ok(result.Value);
    }

    public static Created<T> Created<T>(HttpContext context, string uri, Versioned<T> result)
    {
        if (context.Response.Headers.ETag.Count == 0)
            context.Response.Headers.ETag = $"\"{result.Version}\"";
        return TypedResults.Created(uri, result.Value);
    }

    public static Ok<T> OkEnsureETag<T>(HttpContext context, Versioned<T> result)
    {
        if (context.Response.Headers.ETag.Count == 0)
            context.Response.Headers.ETag = $"\"{result.Version}\"";
        return TypedResults.Ok(result.Value);
    }

    public static NoContent NoContentEnsureETag(HttpContext context, long version)
    {
        if (context.Response.Headers.ETag.Count == 0)
            context.Response.Headers.ETag = $"\"{version}\"";
        return TypedResults.NoContent();
    }
}
