using System.Net;
using AgendaFlow.Infrastructure.Exemplo;
using AgendaFlow.IntegrationTests.Infra;
using Microsoft.Extensions.DependencyInjection;

namespace AgendaFlow.IntegrationTests;

public sealed class DadosDeExemploTests(BancoDeTeste banco)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<bool> CriarAsync()
    {
        using var escopo = banco.Api.Services.CreateScope();
        return await escopo.ServiceProvider.GetRequiredService<DadosDeExemplo>().CriarAsync(Ct);
    }

    [Fact]
    public async Task Cria_uma_empresa_usavel_uma_vez_so()
    {
        Assert.True(await CriarAsync());
        Assert.False(await CriarAsync()); // a segunda vez não mexe em nada

        using var dono = banco.NovaSessao();
        (await dono.EntrarAsync(DadosDeExemplo.EmailDono, DadosDeExemplo.Senha)).Esperar(HttpStatusCode.OK);
        var mes = (await dono.GetAsync("/api/dashboard/mes")).Esperar(HttpStatusCode.OK).Json;
        Assert.True(mes.GetProperty("atual").GetProperty("total").GetInt32() > 0);
        Assert.Equal(2, mes.GetProperty("profissionais").GetArrayLength());

        using var recepcao = banco.NovaSessao();
        (await recepcao.EntrarAsync(DadosDeExemplo.EmailRecepcao, DadosDeExemplo.Senha)).Esperar(HttpStatusCode.OK);
        (await recepcao.GetAsync("/api/dashboard/mes")).Esperar(HttpStatusCode.Forbidden);

        using var visitante = banco.NovaSessao();
        var pagina = (await visitante.GetAsync($"/api/publico/{DadosDeExemplo.Slug}")).Esperar(HttpStatusCode.OK).Json;
        Assert.Equal(3, pagina.GetProperty("servicos").GetArrayLength());
    }
}
