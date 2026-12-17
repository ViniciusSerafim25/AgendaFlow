using System.Net;
using System.Text.Json;
using AgendaFlow.IntegrationTests.Infra;

namespace AgendaFlow.IntegrationTests;

public sealed class EquipeTests(BancoDeTeste banco)
{
    private const string SenhaNova = "outra-senha-456";

    private static string NovoEmail() => $"equipe-{Guid.NewGuid().ToString("N")[..12]}@teste.dev";

    private static (string Email, string Token) LerLink(string link)
    {
        Assert.StartsWith("http://app.teste/convite#", link);
        var partes = link[(link.IndexOf('#') + 1)..].Split('&')
            .Select(p => p.Split('=', 2))
            .ToDictionary(p => p[0], p => Uri.UnescapeDataString(p[1]));
        return (partes["email"], partes["token"]);
    }

    private static async Task<(Guid Id, string Link)> ConvidarAsync(Sessao dono, string email, string papel = "Recepcao")
    {
        var r = (await dono.PostAsync("/api/equipe", new { nome = "Pessoa Convidada", email, papel }))
            .Esperar(HttpStatusCode.Created).Json;
        return (Guid.Parse(r.GetProperty("membro").GetProperty("id").GetString()!), r.GetProperty("link").GetString()!);
    }

    private async Task<Sessao> AceitarAsync(string link, string senha = Sessao.SenhaPadrao)
    {
        var (email, token) = LerLink(link);
        var sessao = banco.NovaSessao();
        (await sessao.PostAsync("/api/auth/convite", new { email, token, senha })).Esperar(HttpStatusCode.OK);
        (await sessao.EntrarAsync(email, senha)).Esperar(HttpStatusCode.OK); // guarda o token de acesso
        return sessao;
    }

    private static async Task<JsonElement> MembroAsync(Sessao dono, Guid id) =>
        (await dono.GetAsync("/api/equipe")).Esperar(HttpStatusCode.OK).Json.EnumerateArray()
            .Single(m => m.GetProperty("id").GetString() == id.ToString());

    [Fact]
    public async Task Convidado_cria_a_senha_pelo_link_entra_na_empresa_certa_e_o_link_nao_serve_de_novo()
    {
        using var dono = banco.NovaSessao();
        await dono.CadastrarAsync();
        var email = NovoEmail();
        var (id, link) = await ConvidarAsync(dono, email);

        Assert.Contains(link, banco.Api.Emails.Para(email).Single().Texto); // também vai por e-mail
        Assert.Equal("ConvitePendente", (await MembroAsync(dono, id)).GetProperty("situacao").GetString());
        // Antes de aceitar, não há senha que sirva.
        using (var antes = banco.NovaSessao())
            (await antes.EntrarAsync(email, Sessao.SenhaPadrao)).Esperar(HttpStatusCode.Unauthorized);

        var (_, token) = LerLink(link);
        using var convidado = banco.NovaSessao();
        var sessao = (await convidado.PostAsync("/api/auth/convite", new { email, token, senha = Sessao.SenhaPadrao }))
            .Esperar(HttpStatusCode.OK).Json.GetProperty("usuario");
        Assert.Equal("Recepcao", sessao.GetProperty("papel").GetString());
        Assert.Equal(dono.EmpresaId.ToString(), sessao.GetProperty("empresa").GetProperty("id").GetString());
        Assert.NotNull((await convidado.RenovarAsync()).Esperar(HttpStatusCode.OK).Texto("tokenAcesso")); // cookie gravado

        // Uma vez só.
        using var deNovo = banco.NovaSessao();
        (await deNovo.PostAsync("/api/auth/convite", new { email, token, senha = "tentando-de-novo" }))
            .Esperar(HttpStatusCode.BadRequest);
        Assert.Equal("Ativo", (await MembroAsync(dono, id)).GetProperty("situacao").GetString());
        Assert.False((await MembroAsync(dono, id)).GetProperty("ehVoce").GetBoolean());
    }

    [Fact]
    public async Task Link_novo_invalida_o_anterior_e_token_adulterado_nao_vale()
    {
        using var dono = banco.NovaSessao();
        await dono.CadastrarAsync();
        var email = NovoEmail();
        var (id, primeiro) = await ConvidarAsync(dono, email);
        var segundo = (await dono.PostAsync($"/api/equipe/{id}/convite", null)).Esperar(HttpStatusCode.OK).Texto("link")!;

        using var visitante = banco.NovaSessao();
        var (_, tokenVelho) = LerLink(primeiro);
        (await visitante.PostAsync("/api/auth/convite", new { email, token = tokenVelho, senha = Sessao.SenhaPadrao }))
            .Esperar(HttpStatusCode.BadRequest);
        (await visitante.PostAsync("/api/auth/convite", new { email, token = "nao-e-um-token", senha = Sessao.SenhaPadrao }))
            .Esperar(HttpStatusCode.BadRequest);

        using var convidado = await AceitarAsync(segundo);
        // Quem já criou a senha não recebe convite novo.
        (await dono.PostAsync($"/api/equipe/{id}/convite", null)).Esperar(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Desativado_perde_o_acesso_na_hora_e_volta_ao_ser_reativado()
    {
        using var dono = banco.NovaSessao();
        await dono.CadastrarAsync();
        var email = NovoEmail();
        var (id, link) = await ConvidarAsync(dono, email);
        using var recepcao = await AceitarAsync(link);

        Assert.Equal("Desativado", (await dono.PostAsync($"/api/equipe/{id}/desativar", null))
            .Esperar(HttpStatusCode.OK).Texto("situacao"));

        (await recepcao.RenovarAsync()).Esperar(HttpStatusCode.Unauthorized);
        using (var outra = banco.NovaSessao())
        {
            var r = (await outra.EntrarAsync(email, Sessao.SenhaPadrao)).Esperar(HttpStatusCode.Unauthorized);
            Assert.Contains("desativado", r.Texto("detail"));
            // Senha errada continua com a mensagem de sempre: não revela que a conta existe.
            Assert.Equal("E-mail ou senha incorretos.", (await outra.EntrarAsync(email, "senha-errada-000")).Texto("detail"));
            var antes = banco.Api.Emails.Para(email).Count;
            (await outra.PostAsync("/api/auth/esqueci-senha", new { email })).Esperar(HttpStatusCode.Accepted);
            Assert.Equal(antes, banco.Api.Emails.Para(email).Count);
        }

        (await dono.PostAsync($"/api/equipe/{id}/reativar", null)).Esperar(HttpStatusCode.OK);
        using var deVolta = banco.NovaSessao();
        (await deVolta.EntrarAsync(email, Sessao.SenhaPadrao)).Esperar(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Dono_nao_desativa_a_si_mesmo_nem_mexe_em_usuario_de_outra_empresa()
    {
        using var dono = banco.NovaSessao();
        await dono.CadastrarAsync();
        var euId = (await dono.GetAsync("/api/auth/eu")).Texto("id")!;
        Assert.True((await MembroAsync(dono, Guid.Parse(euId))).GetProperty("ehVoce").GetBoolean());
        (await dono.PostAsync($"/api/equipe/{euId}/desativar", null)).Esperar(HttpStatusCode.UnprocessableEntity);

        using var outro = banco.NovaSessao();
        await outro.CadastrarAsync();
        var (idDoOutro, _) = await ConvidarAsync(outro, NovoEmail());
        (await dono.PostAsync($"/api/equipe/{idDoOutro}/desativar", null)).Esperar(HttpStatusCode.NotFound);
        (await dono.PostAsync($"/api/equipe/{idDoOutro}/convite", null)).Esperar(HttpStatusCode.NotFound);
        Assert.DoesNotContain((await dono.GetAsync("/api/equipe")).Json.EnumerateArray(),
            m => m.GetProperty("id").GetString() == idDoOutro.ToString());
    }

    [Fact]
    public async Task Segundo_dono_pode_ser_desativado_pelo_primeiro_e_email_repetido_da_409()
    {
        using var dono = banco.NovaSessao();
        await dono.CadastrarAsync();
        var email = NovoEmail();
        var (id, link) = await ConvidarAsync(dono, email, papel: "Dono");
        using var socio = await AceitarAsync(link);
        (await socio.GetAsync("/api/equipe")).Esperar(HttpStatusCode.OK); // dono de verdade

        (await dono.PostAsync($"/api/equipe/{id}/desativar", null)).Esperar(HttpStatusCode.OK);
        (await dono.PostAsync("/api/equipe", new { nome = "Repetido", email, papel = "Recepcao" })).Esperar(HttpStatusCode.Conflict);
        (await dono.PostAsync("/api/equipe", new { nome = "Repetido", email = dono.Email, papel = "Recepcao" })).Esperar(HttpStatusCode.Conflict);
        (await dono.PostAsync("/api/equipe", new { nome = "X", email = "nao-e-email", papel = "Gerente" }))
            .Esperar(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Trocar_senha_confere_a_atual_e_derruba_as_outras_sessoes_mas_nao_esta()
    {
        using var dono = banco.NovaSessao();
        await dono.CadastrarAsync();
        using var outroComputador = banco.NovaSessao();
        (await outroComputador.EntrarAsync(dono.Email, Sessao.SenhaPadrao)).Esperar(HttpStatusCode.OK);

        var errada = (await dono.PostAsync("/api/auth/senha", new { senhaAtual = "nao-e-esta-000", novaSenha = SenhaNova }))
            .Esperar(HttpStatusCode.BadRequest);
        Assert.True(errada.Json.GetProperty("errors").TryGetProperty("senhaAtual", out _));

        (await dono.PostAsync("/api/auth/senha", new { senhaAtual = Sessao.SenhaPadrao, novaSenha = SenhaNova }))
            .Esperar(HttpStatusCode.NoContent);

        (await outroComputador.RenovarAsync()).Esperar(HttpStatusCode.Unauthorized);
        (await dono.RenovarAsync()).Esperar(HttpStatusCode.OK);
        using var depois = banco.NovaSessao();
        (await depois.EntrarAsync(dono.Email, Sessao.SenhaPadrao)).Esperar(HttpStatusCode.Unauthorized);
        (await depois.EntrarAsync(dono.Email, SenhaNova)).Esperar(HttpStatusCode.OK);
    }
}
