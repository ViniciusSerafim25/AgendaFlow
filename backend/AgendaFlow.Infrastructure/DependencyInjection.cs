using AgendaFlow.Application.Abstracoes;
using AgendaFlow.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AgendaFlow.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var conexao = config.GetConnectionString("AgendaFlow")
            ?? throw new InvalidOperationException("Defina ConnectionStrings:AgendaFlow.");

        services.AddDbContext<AppDbContext>(o => o.UseSqlServer(conexao, sql =>
            // Azure SQL tem falhas transitórias (failover, limites): repete a operação automaticamente.
            sql.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(10), errorNumbersToAdd: null)));
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<InicializadorBanco>();
        services.AddSingleton(TimeProvider.System);
        return services;
    }
}
