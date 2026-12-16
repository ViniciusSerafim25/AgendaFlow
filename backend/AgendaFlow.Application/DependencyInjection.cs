using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace AgendaFlow.Application;

public static class DependencyInjection
{
    /// <summary>Casos de uso e validadores (FluentValidation) desta camada.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);
        return services;
    }
}
