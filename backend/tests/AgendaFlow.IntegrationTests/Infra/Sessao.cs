using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace AgendaFlow.IntegrationTests.Infra;

/// <summary>
/// Um "navegador" falando com a API: guarda os cookies (token de renovação) e o token de acesso.
/// </summary>
public sealed class Sessao(HttpClient http) : IDisposable
{
    public const string SenhaPadrao = "senha-segura-123";

    public HttpClient Http { get; } = http;
    public string? TokenAcesso { get; private set; }
    public string Email { get; private set; } = "";
    public Guid EmpresaId { get; private set; }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Cadastra uma empresa nova (nome e e-mail únicos) e guarda o token.</summary>
    public async Task<Resposta> CadastrarAsync(string? nomeEmpresa = null, string? email = null, string? slug = null)
    {
        var sufixo = Guid.NewGuid().ToString("N")[..8];
        Email = email ?? $"dono-{sufixo}@teste.dev";
        var r = await PostAsync("/api/auth/cadastro", new
        {
            nomeEmpresa = nomeEmpresa ?? $"Empresa {sufixo}",
            slug,
            nome = "Dono Teste",
            email = Email,
            senha = SenhaPadrao,
        });
        GuardarToken(r);
        return r;
    }

    public async Task<Resposta> EntrarAsync(string email, string senha)
    {
        var r = await PostAsync("/api/auth/login", new { email, senha });
        GuardarToken(r);
        return r;
    }

    public async Task<Resposta> RenovarAsync()
    {
        var r = await PostAsync("/api/auth/renovar", null);
        GuardarToken(r);
        return r;
    }

    public async Task<Resposta> GetAsync(string url)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Get, url);
        return await EnviarAsync(pedido);
    }

    public async Task<Resposta> PostAsync(string url, object? corpo)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = corpo is null ? null : JsonContent.Create(corpo),
        };
        return await EnviarAsync(pedido);
    }

    public async Task<Resposta> PutAsync(string url, object corpo)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Put, url) { Content = JsonContent.Create(corpo) };
        return await EnviarAsync(pedido);
    }

    public async Task<Resposta> DeleteAsync(string url)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Delete, url);
        return await EnviarAsync(pedido);
    }

    /// <summary>Id do registro devolvido na resposta (campo "id").</summary>
    public static Guid IdDe(Resposta r) => Guid.Parse(r.Texto("id")!);

    private async Task<Resposta> EnviarAsync(HttpRequestMessage pedido)
    {
        if (TokenAcesso is not null)
            pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", TokenAcesso);
        var resposta = await Http.SendAsync(pedido, Ct);
        var texto = await resposta.Content.ReadAsStringAsync(Ct);
        return new Resposta(resposta, texto.TrimStart() is ['{' or '[', ..] ? JsonDocument.Parse(texto).RootElement : default);
    }

    /// <summary>Usa este token em vez do da sessão (ex.: token adulterado ou vencido).</summary>
    public void UsarToken(string? token) => TokenAcesso = token;

    private void GuardarToken(Resposta r)
    {
        if (!r.Http.IsSuccessStatusCode) return;
        TokenAcesso = r.Texto("tokenAcesso");
        EmpresaId = Guid.Parse(r.Json.GetProperty("usuario").GetProperty("empresa").GetProperty("id").GetString()!);
    }

    public void Dispose() => Http.Dispose();
}

public sealed record Resposta(HttpResponseMessage Http, JsonElement Json)
{
    public HttpStatusCode Status => Http.StatusCode;

    public Resposta Esperar(HttpStatusCode status)
    {
        Assert.True(status == Status, $"Esperado {(int)status}, veio {(int)Status}: {Json}");
        return this;
    }

    public string? Texto(string propriedade) =>
        Json.ValueKind == JsonValueKind.Object && Json.TryGetProperty(propriedade, out var v) ? v.GetString() : null;

    /// <summary>Valor de um cookie definido por esta resposta (Set-Cookie), com os atributos.</summary>
    public string? SetCookie(string nome) =>
        Http.Headers.TryGetValues("Set-Cookie", out var valores)
            ? valores.FirstOrDefault(v => v.StartsWith(nome + "=", StringComparison.Ordinal))
            : null;
}
