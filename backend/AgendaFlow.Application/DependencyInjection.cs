using AgendaFlow.Application.Agenda;
using AgendaFlow.Application.Clientes;
using AgendaFlow.Application.Configuracoes;
using AgendaFlow.Application.Dashboard;
using AgendaFlow.Application.Profissionais;
using AgendaFlow.Application.Publico;
using AgendaFlow.Application.Servicos;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace AgendaFlow.Application;

public static class DependencyInjection
{
    /// <summary>Casos de uso e validadores (FluentValidation) desta camada.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);
        services.AddScoped<ServicoClientes>();
        services.AddScoped<ServicoServicos>();
        services.AddScoped<ServicoProfissionais>();
        services.AddScoped<ServicoAgenda>();
        services.AddScoped<ServicoDisponibilidade>();
        services.AddScoped<ServicoBloqueios>();
        services.AddScoped<ServicoPaginaPublica>();
        services.AddScoped<ServicoConfiguracoes>();
        services.AddScoped<ServicoDashboard>();
        return services;
    }
}
