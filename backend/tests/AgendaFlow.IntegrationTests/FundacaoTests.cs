using System.Net;
using AgendaFlow.IntegrationTests.Infra;
using Microsoft.EntityFrameworkCore;

namespace AgendaFlow.IntegrationTests;

/// <summary>A API sobe, aplica as migrations e enxerga o banco.</summary>
public sealed class FundacaoTests(BancoDeTeste banco)
{
    [Fact]
    public async Task Health_check_responde_saudavel_com_o_banco()
    {
        using var http = banco.Api.CreateClient();
        var resposta = await http.GetAsync("/api/health", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("Healthy", await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Todas_as_migrations_foram_aplicadas()
    {
        await using var db = banco.Contexto();
        var pendentes = await db.Database.GetPendingMigrationsAsync(TestContext.Current.CancellationToken);
        Assert.Empty(pendentes);
    }

    [Fact]
    public async Task Rota_inexistente_responde_404_em_problem_details_para_quem_esta_logado()
    {
        using var s = banco.NovaSessao();
        // Anônimo recebe 401 (a política padrão exige login), o que não revela quais rotas existem.
        (await s.GetAsync("/api/nao-existe")).Esperar(HttpStatusCode.Unauthorized);

        await s.CadastrarAsync();
        var resposta = (await s.GetAsync("/api/nao-existe")).Esperar(HttpStatusCode.NotFound);
        Assert.Equal("application/problem+json", resposta.Http.Content.Headers.ContentType?.MediaType);
    }
}
