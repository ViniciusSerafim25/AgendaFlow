using System.Net;
using System.Security.Claims;
using System.Text;
using AgendaFlow.IntegrationTests.Infra;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AgendaFlow.IntegrationTests;

/// <summary>Cadastro, login, tokens e proteção das rotas.</summary>
public sealed class AutenticacaoTests(BancoDeTeste banco)
{
    // ---------------- Cadastro ----------------

    [Fact]
    public async Task Cadastro_cria_empresa_e_dono_e_ja_abre_a_sessao()
    {
        using var s = banco.NovaSessao();
        var sufixo = Guid.NewGuid().ToString("N")[..6];
        var r = (await s.CadastrarAsync(nomeEmpresa: $"Barbearia do Zé {sufixo}")).Esperar(HttpStatusCode.Created);

        var usuario = r.Json.GetProperty("usuario");
        Assert.Equal("Dono", usuario.GetProperty("papel").GetString());
        Assert.Equal($"barbearia-do-ze-{sufixo}", usuario.GetProperty("empresa").GetProperty("slug").GetString());
        Assert.Equal("America/Sao_Paulo", usuario.GetProperty("empresa").GetProperty("fusoHorario").GetString());
        Assert.False(string.IsNullOrEmpty(s.TokenAcesso));

        // Token de renovação: cookie HttpOnly, SameSite=Strict, só para /api/auth.
        var cookie = r.SetCookie("af_renovacao");
        Assert.NotNull(cookie);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api/auth", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("af_renovacao", r.Json.ToString()); // nunca no corpo

        var eu = (await s.GetAsync("/api/auth/eu")).Esperar(HttpStatusCode.OK);
        Assert.Equal(s.Email, eu.Texto("email"));
        Assert.Equal(s.EmpresaId.ToString(), eu.Json.GetProperty("empresa").GetProperty("id").GetString());
    }

    [Fact]
    public async Task Endereco_em_uso_e_recusado_com_uma_sugestao_livre()
    {
        var nome = $"Salão Bella {Guid.NewGuid().ToString("N")[..6]}";
        using var primeiro = banco.NovaSessao();
        (await primeiro.CadastrarAsync(nomeEmpresa: nome)).Esperar(HttpStatusCode.Created);

        using var segundo = banco.NovaSessao();
        var r = (await segundo.CadastrarAsync(nomeEmpresa: nome)).Esperar(HttpStatusCode.Conflict);
        var sugestao = r.Texto("sugestao");
        Assert.EndsWith("-2", sugestao);

        // A sugestão está mesmo livre.
        (await segundo.CadastrarAsync(nomeEmpresa: nome, slug: sugestao)).Esperar(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Email_ja_cadastrado_e_recusado_sem_criar_a_empresa()
    {
        using var primeiro = banco.NovaSessao();
        await primeiro.CadastrarAsync();

        using var segundo = banco.NovaSessao();
        var slug = $"nao-deve-existir-{Guid.NewGuid().ToString("N")[..6]}";
        (await segundo.CadastrarAsync(email: primeiro.Email.ToUpperInvariant(), slug: slug)).Esperar(HttpStatusCode.Conflict);

        await using var db = banco.Contexto();
        Assert.False(db.Empresas.Any(e => e.Slug == slug)); // a transação desfez a empresa
    }

    [Fact]
    public async Task Cadastro_invalido_volta_os_erros_por_campo()
    {
        using var s = banco.NovaSessao();
        var r = (await s.PostAsync("/api/auth/cadastro", new { nomeEmpresa = "", nome = "", email = "nao-e-email", senha = "123" }))
            .Esperar(HttpStatusCode.BadRequest);
        var erros = r.Json.GetProperty("errors");
        foreach (var campo in new[] { "nomeEmpresa", "nome", "email", "senha" })
            Assert.True(erros.TryGetProperty(campo, out _), $"faltou o erro de {campo}: {erros}");
    }

    // ---------------- Login ----------------

    [Fact]
    public async Task Senha_errada_e_email_inexistente_dao_a_mesma_resposta()
    {
        using var dono = banco.NovaSessao();
        await dono.CadastrarAsync();

        using var s = banco.NovaSessao();
        var errada = (await s.EntrarAsync(dono.Email, "senha-errada-123")).Esperar(HttpStatusCode.Unauthorized);
        var inexistente = (await s.EntrarAsync("ninguem@teste.dev", "senha-errada-123")).Esperar(HttpStatusCode.Unauthorized);
        Assert.Equal(errada.Texto("detail"), inexistente.Texto("detail"));

        (await s.EntrarAsync(dono.Email, Sessao.SenhaPadrao)).Esperar(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Cinco_senhas_erradas_travam_a_conta()
    {
        using var dono = banco.NovaSessao();
        await dono.CadastrarAsync();

        using var s = banco.NovaSessao();
        for (var i = 0; i < 4; i++)
            (await s.EntrarAsync(dono.Email, "senha-errada-123")).Esperar(HttpStatusCode.Unauthorized);
        (await s.EntrarAsync(dono.Email, "senha-errada-123")).Esperar(HttpStatusCode.Locked);
        // Travada: nem a senha certa entra.
        (await s.EntrarAsync(dono.Email, Sessao.SenhaPadrao)).Esperar(HttpStatusCode.Locked);
    }

    // ---------------- Rotas protegidas ----------------

    [Fact]
    public async Task Sem_token_ou_com_token_invalido_nada_abre()
    {
        using var s = banco.NovaSessao();
        (await s.GetAsync("/api/auth/eu")).Esperar(HttpStatusCode.Unauthorized);

        await s.CadastrarAsync();
        var valido = s.TokenAcesso!;

        // Assinatura adulterada.
        s.UsarToken(valido[..^4] + (valido[^4..] == "AAAA" ? "BBBB" : "AAAA"));
        (await s.GetAsync("/api/auth/eu")).Esperar(HttpStatusCode.Unauthorized);

        // Assinado com outra chave (alguém tentando forjar um token).
        s.UsarToken(Forjar(DateTime.UtcNow.AddMinutes(10), "outra-chave-qualquer-com-mais-de-32-caracteres!!", s.EmpresaId));
        (await s.GetAsync("/api/auth/eu")).Esperar(HttpStatusCode.Unauthorized);

        // Assinatura certa, mas vencido.
        s.UsarToken(Forjar(DateTime.UtcNow.AddMinutes(-5), ApiDeTeste.ChaveJwt, s.EmpresaId));
        (await s.GetAsync("/api/auth/eu")).Esperar(HttpStatusCode.Unauthorized);

        s.UsarToken(valido);
        (await s.GetAsync("/api/auth/eu")).Esperar(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Cada_token_carrega_a_propria_empresa()
    {
        using var a = banco.NovaSessao();
        using var b = banco.NovaSessao();
        await a.CadastrarAsync();
        await b.CadastrarAsync();
        Assert.NotEqual(a.EmpresaId, b.EmpresaId);

        var euA = (await a.GetAsync("/api/auth/eu")).Esperar(HttpStatusCode.OK);
        var euB = (await b.GetAsync("/api/auth/eu")).Esperar(HttpStatusCode.OK);
        Assert.Equal(a.EmpresaId.ToString(), euA.Json.GetProperty("empresa").GetProperty("id").GetString());
        Assert.Equal(b.EmpresaId.ToString(), euB.Json.GetProperty("empresa").GetProperty("id").GetString());
    }

    [Fact]
    public async Task Limite_de_tentativas_por_ip_nas_rotas_de_conta()
    {
        await using var api = new ApiDeTeste(banco.Conexao, authPorMinuto: 3);
        using var s = banco.NovaSessao(api);
        for (var i = 0; i < 3; i++)
            (await s.EntrarAsync("ninguem@teste.dev", "qualquer-senha")).Esperar(HttpStatusCode.Unauthorized);
        (await s.EntrarAsync("ninguem@teste.dev", "qualquer-senha")).Esperar(HttpStatusCode.TooManyRequests);
    }

    /// <summary>Monta um token como a API faria, com a chave e a validade escolhidas.</summary>
    private static string Forjar(DateTime expira, string chave, Guid empresaId) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "agendaflow",
            Audience = "agendaflow",
            IssuedAt = expira.AddMinutes(-15),
            NotBefore = expira.AddMinutes(-15),
            Expires = expira,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(chave)), SecurityAlgorithms.HmacSha256),
            Subject = new ClaimsIdentity([
                new Claim("sub", Guid.NewGuid().ToString()),
                new Claim("empresa_id", empresaId.ToString()),
                new Claim("papel", "Dono"),
            ]),
        });
}
