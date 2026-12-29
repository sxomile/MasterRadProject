namespace MasterRad.Api.Infrastructure;

public enum DatabaseProvider
{
    SqlServer,
    Mongo
}

/// <summary>Reads the database selected by the request's route: /api/sql/... or /api/mongo/...</summary>
public class CurrentDatabase(IHttpContextAccessor httpContextAccessor)
{
    public const string RouteKey = "database";

    public DatabaseProvider Provider
    {
        get
        {
            var value = httpContextAccessor.HttpContext?.GetRouteValue(RouteKey) as string;

            return value?.ToLowerInvariant() switch
            {
                "sql" => DatabaseProvider.SqlServer,
                "mongo" => DatabaseProvider.Mongo,
                _ => throw new InvalidOperationException($"The route does not select a known database: '{value}'.")
            };
        }
    }
}
