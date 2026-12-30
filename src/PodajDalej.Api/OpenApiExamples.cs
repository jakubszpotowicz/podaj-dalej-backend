using System.Text.Json;

namespace PodajDalej.Api;

public static class OpenApiExamples
{
    /// <summary>Adds an example body for the request, or for the response with the given status code.</summary>
    public static RouteHandlerBuilder WithExample(this RouteHandlerBuilder builder, object example, int? statusCode = null) =>
        builder.AddOpenApiOperationTransformer((operation, _, _) =>
        {
            var content = statusCode is null
                ? operation.RequestBody?.Content
                : operation.Responses?[statusCode.Value.ToString()].Content;

            foreach (var body in content?.Values ?? [])
            {
                body.Example = JsonSerializer.SerializeToNode(example, JsonSerializerOptions.Web);
            }

            return Task.CompletedTask;
        });
}
