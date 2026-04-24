using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Violet.Api.OpenApi;

/// <summary>
/// Swashbuckle schema filter that tags every <see cref="PagedResult{T}"/>
/// schema with a canonical description so consumers (and the TypeScript
/// client generator) see one consistent envelope across endpoints. Plan-007 T16.
/// </summary>
public sealed class PagedResultSchemaFilter : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
        if (!context.Type.IsGenericType || context.Type.GetGenericTypeDefinition() != typeof(PagedResult<>))
        {
            return;
        }

        schema.Description ??= "Paginated envelope — offset paging today, cursor paging reserved via nextCursor.";
        schema.Example = new OpenApiObject
        {
            ["items"] = new OpenApiArray(),
            ["page"] = new OpenApiInteger(1),
            ["pageSize"] = new OpenApiInteger(20),
            ["totalCount"] = new OpenApiInteger(0),
            ["nextCursor"] = new OpenApiNull(),
        };
    }
}

/// <summary>
/// Attaches the <c>traceId</c> extension to every <c>ProblemDetails</c>
/// schema in the emitted Swagger document — the runtime already writes
/// <c>traceId</c> into the body, this advertises it to consumers. Plan-007 T16.
/// </summary>
public sealed class ProblemDetailsTraceIdSchemaFilter : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
        if (context.Type != typeof(Microsoft.AspNetCore.Mvc.ProblemDetails))
        {
            return;
        }

        if (!schema.Properties.ContainsKey("traceId"))
        {
            schema.Properties["traceId"] = new OpenApiSchema
            {
                Type = "string",
                Description = "W3C trace id correlating this response with the server-side trace.",
                Nullable = true,
            };
        }
    }
}
