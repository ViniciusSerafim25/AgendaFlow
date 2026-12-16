using System.Net;
using AgendaFlow.IntegrationTests.Infra;

namespace AgendaFlow.IntegrationTests;

/// <summary>Renovação de sessão (rotação e reuso), saída e redefinição de senha.</summary>
public sealed class SessaoESenhaTests(BancoDeTeste banco)
{
    [Fact]
    public async Task Renovar_troca_os_dois_tokens()
    {
        using var s = banco.NovaSessao();
        var cadastro = await s.CadastrarAsync();
        var acessoAntes = s.TokenAcesso;
        var cookieAntes = cadastro.SetCookie("af_renovacao");

        var r = (await s.RenovarAsync()).Esperar(HttpStatusCode.OK);
        Assert.NotEqual(acessoAntes, s.TokenAcesso);
        Assert.NotEqual(Valor(cookieAntes), Valor(r.SetCookie("af_renovacao")));
        (await s.GetAsync("/api/auth/eu")).Esperar(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Reusar_um_token_de_renovacao_antigo_derruba_a_sessao_inteira()
    {
        using var vitima = banco.NovaSessao();
        var cadastro = await vitima.CadastrarAsync();
        var tokenCopiado = Valor(cadastro.SetCookie("af_renovacao"))!;

        // A vítima renova normalmente: o token copiado agora está "usado".
        (await vitima.RenovarAsync()).Esperar(HttpStatusCode.OK);

        // O atacante tenta usar a cópia antiga: recusado...
        using var atacante = new HttpClient(banco.Api.Server.CreateHandler()) { BaseAddress = new Uri("http://localhost") };
        using var pedido = new HttpRequestMessage(HttpMethod.Post, "/api/auth/renovar");
        pedido.Headers.Add("Cookie", $"af_renovacao={tokenCopiado}");
        var resposta = await atacante.SendAsync(pedido, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);

        // ...e, como houve reuso, a sessão da vítima também cai (ninguém sabe qual cópia é a legítima).
        (await vitima.RenovarAsync()).Esperar(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Sair_invalida_a_renovacao()
    {
        using var s = banco.NovaSessao();
        await s.CadastrarAsync();
        var r = (await s.PostAsync("/api/auth/sair", null)).Esperar(HttpStatusCode.NoContent);
        Assert.Contains("expires=", r.SetCookie("af_renovacao") ?? "", StringComparison.OrdinalIgnoreCase); // cookie apagado
        (await s.RenovarAsync()).Esperar(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Esqueci_senha_responde_igual_com_ou_sem_conta()
    {
        using var s = banco.NovaSessao();
        var semConta = $"ninguem-{Guid.NewGuid():N}@teste.dev";
        var r = (await s.PostAsync("/api/auth/esqueci-senha", new { email = semConta })).Esperar(HttpStatusCode.Accepted);
        Assert.Empty(banco.Api.Emails.Para(semConta));

        using var dono = banco.NovaSessao();
        await dono.CadastrarAsync();
        var comConta = (await s.PostAsync("/api/auth/esqueci-senha", new { email = dono.Email })).Esperar(HttpStatusCode.Accepted);
        Assert.Equal(r.Texto("mensagem"), comConta.Texto("mensagem"));
        Assert.Single(banco.Api.Emails.Para(dono.Email));
    }

    [Fact]
    public async Task Redefinir_senha_pelo_link_troca_a_senha_uma_vez_e_derruba_as_sessoes()
    {
        using var dono = banco.NovaSessao();
        await dono.CadastrarAsync();

        using var outro = banco.NovaSessao();
        (await outro.PostAsync("/api/auth/esqueci-senha", new { email = dono.Email })).Esperar(HttpStatusCode.Accepted);
        var (email, token) = LerLink(banco.Api.Emails.Para(dono.Email).Single().Texto);
        Assert.Equal(dono.Email, email);

        const string novaSenha = "outra-senha-456";
        (await outro.PostAsync("/api/auth/redefinir-senha", new { email, token, novaSenha })).Esperar(HttpStatusCode.NoContent);

        // A senha antiga não vale mais; a nova sim.
        (await outro.EntrarAsync(dono.Email, Sessao.SenhaPadrao)).Esperar(HttpStatusCode.Unauthorized);
        (await outro.EntrarAsync(dono.Email, novaSenha)).Esperar(HttpStatusCode.OK);

        // A sessão que estava aberta antes da troca não renova mais.
        (await dono.RenovarAsync()).Esperar(HttpStatusCode.Unauthorized);

        // O mesmo link não funciona duas vezes.
        var reuso = (await outro.PostAsync("/api/auth/redefinir-senha", new { email, token, novaSenha = "mais-uma-senha-789" }))
            .Esperar(HttpStatusCode.BadRequest);
        Assert.True(reuso.Json.GetProperty("errors").TryGetProperty("token", out _));
    }

    [Fact]
    public async Task Link_adulterado_e_recusado()
    {
        using var dono = banco.NovaSessao();
        await dono.CadastrarAsync();
        using var s = banco.NovaSessao();
        (await s.PostAsync("/api/auth/redefinir-senha", new { email = dono.Email, token = "AAAA-token-inventado", novaSenha = "nova-senha-123" }))
            .Esperar(HttpStatusCode.BadRequest);
        (await s.EntrarAsync(dono.Email, Sessao.SenhaPadrao)).Esperar(HttpStatusCode.OK); // senha intacta
    }

    // ---------------- apoio ----------------

    private static string? Valor(string? setCookie) => setCookie?.Split(';')[0].Split('=', 2)[1];

    /// <summary>Tira e-mail e token do link ".../redefinir-senha#email=...&amp;token=...".</summary>
    private static (string Email, string Token) LerLink(string texto)
    {
        var link = texto.Split('\n').Single(l => l.Contains("/redefinir-senha#"));
        Assert.StartsWith("http://app.teste/redefinir-senha#", link);
        var partes = link[(link.IndexOf('#') + 1)..].Split('&')
            .Select(p => p.Split('=', 2))
            .ToDictionary(p => p[0], p => Uri.UnescapeDataString(p[1]));
        return (partes["email"], partes["token"]);
    }
}
