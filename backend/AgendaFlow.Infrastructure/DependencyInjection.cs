using AgendaFlow.Application.Abstracoes;
using AgendaFlow.Application.Autenticacao;
using AgendaFlow.Application.Equipe;
using AgendaFlow.Infrastructure.Email;
using AgendaFlow.Infrastructure.Exemplo;
using AgendaFlow.Infrastructure.Identidade;
using AgendaFlow.Infrastructure.Persistencia;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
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
        services.AddScoped<ITravaDeAgenda, Agenda.TravaDeAgenda>();
        services.AddScoped<InicializadorBanco>();
        services.AddScoped<DadosDeExemplo>();
        services.AddSingleton(TimeProvider.System);

        AddIdentidade(services);
        // E-mail: SMTP quando configurado (Mailpit no Docker Compose); senão, só no log (desenvolvimento e testes).
        services.AddOptions<OpcoesSmtp>().BindConfiguration(OpcoesSmtp.Secao).ValidateDataAnnotations();
        if (!string.IsNullOrWhiteSpace(config[$"{OpcoesSmtp.Secao}:Host"]))
            services.AddSingleton<IEnviadorEmail, EnviadorEmailSmtp>();
        else
            services.AddSingleton<IEnviadorEmail, EnviadorEmailLog>();
        return services;
    }

    private static void AddIdentidade(IServiceCollection services)
    {
        // Só o núcleo do Identity (usuários, senhas, bloqueio, tokens de redefinição): sem cookies nem telas.
        services.AddIdentityCore<Usuario>(o =>
            {
                // Senha: tamanho mínimo; exigir maiúscula/símbolo atrapalha mais do que protege.
                o.Password.RequiredLength = 8;
                o.Password.RequireDigit = false;
                o.Password.RequireLowercase = false;
                o.Password.RequireUppercase = false;
                o.Password.RequireNonAlphanumeric = false;
                o.Password.RequiredUniqueChars = 1;

                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                o.Lockout.AllowedForNewUsers = true;

                o.User.RequireUniqueEmail = true;
            })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders()
            .AddTokenProvider<ProvedorConvite>(Convites.Provedor);

        // Os tokens de redefinição de senha são protegidos pelo Data Protection; valem 2 horas e uma vez só
        // (usar troca o security stamp, invalidando o token).
        services.AddDataProtection().SetApplicationName("agendaflow").PersistKeysToDbContext<AppDbContext>();
        services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromHours(2));

        services.AddOptions<OpcoesJwt>().BindConfiguration(OpcoesJwt.Secao).ValidateDataAnnotations().ValidateOnStart();
        services.AddScoped<GeradorTokens>();
        services.AddScoped<IServicoAutenticacao, ServicoAutenticacao>();
        services.AddScoped<IServicoEquipe, ServicoEquipe>();
    }
}
