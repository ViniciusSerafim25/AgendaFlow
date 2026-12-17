using System.Collections.Concurrent;
using AgendaFlow.Application.Abstracoes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace AgendaFlow.IntegrationTests.Infra;

/// <summary>A API de verdade, em memória, ligada ao SQL Server do container.</summary>
public sealed class ApiDeTeste(string conexao, int authPorMinuto = 10_000, int publicoPorMinuto = 10_000) : WebApplicationFactory<Program>
{
    /// <summary>Chave só dos testes (a de desenvolvimento fica no user-secrets; a de produção, no ambiente).</summary>
    public const string ChaveJwt = "chave-dos-testes-de-integracao-agendaflow-0123456789";

    public CaixaDeEmailDeTeste Emails { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:AgendaFlow", conexao);
        builder.UseSetting("Banco:AplicarMigrationsAoIniciar", "true");
        builder.UseSetting("Jwt:Chave", ChaveJwt);
        builder.UseSetting("App:UrlFrontend", "http://app.teste");
        // Limite de tentativas alto para os testes não esbarrarem nele (há um teste próprio com limite baixo).
        builder.UseSetting("Limites:AuthPorMinuto", authPorMinuto.ToString());
        builder.UseSetting("Limites:PublicoAlteracoesPorMinuto", publicoPorMinuto.ToString());
        builder.UseSetting("Limites:PublicoConsultasPorMinuto", "10000");
        builder.ConfigureTestServices(s => s.AddSingleton<IEnviadorEmail>(Emails));
    }
}

/// <summary>Guarda os e-mails "enviados" para os testes lerem (ex.: o link de redefinir senha).</summary>
public sealed class CaixaDeEmailDeTeste : IEnviadorEmail
{
    private readonly ConcurrentQueue<MensagemEmail> _mensagens = new();

    public Task EnviarAsync(MensagemEmail mensagem, CancellationToken ct = default)
    {
        _mensagens.Enqueue(mensagem);
        return Task.CompletedTask;
    }

    public IReadOnlyList<MensagemEmail> Para(string email) =>
        _mensagens.Where(m => string.Equals(m.Para, email, StringComparison.OrdinalIgnoreCase)).ToList();
}
