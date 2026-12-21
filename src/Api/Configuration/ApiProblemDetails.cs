using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Api.Configuration;

public static class ApiProblemDetails
{
    public static ProblemHttpResult FromError<TError>(int status, TError error)
    {
        var extensions = JsonSerializer.SerializeToElement<object?>(error, JsonSerializerOptions.Web).EnumerateObject()
            .ToDictionary(property => property.Name, property => (object?)property.Value);
        return TypedResults.Problem(statusCode: status, extensions: extensions);
    }
}
