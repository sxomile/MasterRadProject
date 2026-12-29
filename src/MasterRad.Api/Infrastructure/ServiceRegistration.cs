using MasterRad.Api.Repositories;
using MasterRad.Api.Repositories.Mongo;
using MasterRad.Api.Repositories.SqlServer;
using MasterRad.Api.Services;
using MasterRad.Api.Testing;
using MongoDB.Driver;

namespace MasterRad.Api.Infrastructure;

public static class ServiceRegistration
{
    public static IServiceCollection AddDatabases(this IServiceCollection services, IConfiguration configuration)
    {
        var sqlConnectionString = configuration.GetConnectionString("SqlServer")
            ?? throw new InvalidOperationException("Connection string 'SqlServer' is missing.");
        var mongoUrl = MongoUrl.Create(configuration.GetConnectionString("Mongo")
            ?? throw new InvalidOperationException("Connection string 'Mongo' is missing."));

        services.AddSingleton(new SqlConnectionFactory(sqlConnectionString));
        services.AddSingleton<IMongoClient>(_ => new MongoClient(mongoUrl));
        services.AddSingleton(sp => sp.GetRequiredService<IMongoClient>().GetDatabase(mongoUrl.DatabaseName));

        services.AddHttpContextAccessor();
        services.AddScoped<CurrentDatabase>();

        return services;
    }

    public static IServiceCollection AddRepositories(this IServiceCollection services)
    {
        services.AddRepository<IMestoRepository, SqlMestoRepository, MongoMestoRepository>();
        services.AddRepository<IStudentRepository, SqlStudentRepository, MongoStudentRepository>();
        services.AddRepository<IProizvodjacRepository, SqlProizvodjacRepository, MongoProizvodjacRepository>();
        services.AddRepository<INastavnikRepository, SqlNastavnikRepository, MongoNastavnikRepository>();
        services.AddRepository<IDobavljacRepository, SqlDobavljacRepository, MongoDobavljacRepository>();
        services.AddRepository<IZaposleniRepository, SqlZaposleniRepository, MongoZaposleniRepository>();
        services.AddRepository<IProizvodRepository, SqlProizvodRepository, MongoProizvodRepository>();

        services.AddRepository<ISlucaj1TestRepository, SqlSlucaj1TestRepository, MongoSlucaj1TestRepository>();

        return services;
    }

    public static IServiceCollection AddServices(this IServiceCollection services)
    {
        services.AddScoped<MestoService>();
        services.AddScoped<StudentService>();
        services.AddScoped<ProizvodjacService>();
        services.AddScoped<NastavnikService>();
        services.AddScoped<DobavljacService>();
        services.AddScoped<ZaposleniService>();
        services.AddScoped<ProizvodService>();

        services.AddSingleton<MeasurementLock>();
        services.AddSingleton<MongoCpuClock>();
        services.AddSingleton<MongoQueryMeter>();
        services.AddScoped<Slucaj1TestService>();

        return services;
    }

    /// <summary>Registers both implementations; the interface resolves to the one the request selected.</summary>
    private static void AddRepository<TRepository, TSql, TMongo>(this IServiceCollection services)
        where TRepository : class
        where TSql : class, TRepository
        where TMongo : class, TRepository
    {
        services.AddScoped<TSql>();
        services.AddScoped<TMongo>();
        services.AddScoped<TRepository>(sp => sp.GetRequiredService<CurrentDatabase>().Provider switch
        {
            DatabaseProvider.SqlServer => sp.GetRequiredService<TSql>(),
            DatabaseProvider.Mongo => sp.GetRequiredService<TMongo>(),
            var provider => throw new InvalidOperationException($"Unsupported database provider: {provider}.")
        });
    }
}
