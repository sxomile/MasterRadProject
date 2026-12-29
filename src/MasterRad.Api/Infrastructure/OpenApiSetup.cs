using System.Text.Json.Nodes;
using Microsoft.OpenApi;

namespace MasterRad.Api.Infrastructure;

public static class OpenApiSetup
{
    /// <summary>Describes the API and offers the database as a choice between sql and mongo.</summary>
    public static IServiceCollection AddApiDescription(this IServiceCollection services) =>
        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = "SQL Server vs. MongoDB";
                return Task.CompletedTask;
            });

            options.AddOperationTransformer((operation, _, _) =>
            {
                var database = operation.Parameters?.OfType<OpenApiParameter>()
                    .FirstOrDefault(p => p.Name == CurrentDatabase.RouteKey);

                if (database is not null)
                {
                    database.Schema = new OpenApiSchema
                    {
                        Type = JsonSchemaType.String,
                        Enum = [JsonValue.Create("sql"), JsonValue.Create("mongo")]
                    };

                    // List it first, as in the URL.
                    operation.Parameters!.Remove(database);
                    operation.Parameters.Insert(0, database);
                }

                return Task.CompletedTask;
            });
        });

    /// <summary>Serves the OpenAPI document and Swagger UI at /swagger.</summary>
    public static void UseSwaggerPage(this WebApplication app)
    {
        app.MapOpenApi();
        app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "v1"));
    }
}
