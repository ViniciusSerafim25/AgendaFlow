using System.Net;
using System.Text.Json;
using AgendaFlow.IntegrationTests.Infra;

namespace AgendaFlow.IntegrationTests;

public sealed class ServicosEProfissionaisTests(BancoDeTeste banco)
{
    private static object Servico(string nome = "Corte", int duracao = 30, int intervalo = 0, decimal preco = 45m) =>
        new { nome, descricao = (string?)null, duracaoMinutos = duracao, intervaloAposMinutos = intervalo, preco };

    private static object Profissional(string nome = "João", string? telefone = null) =>
        new { nome, email = (string?)null, telefone };

    private static async Task<Guid> CriarAsync(Sessao s, string url, object corpo) =>
        Sessao.IdDe((await s.PostAsync(url, corpo)).Esperar(HttpStatusCode.Created));

    // ---------------- Serviços ----------------

    [Fact]
    public async Task Servico_cadastra_edita_desativa_e_reativa()
    {
        using var s = banco.NovaSessao();
        await s.CadastrarAsync();

        var criado = (await s.PostAsync("/api/servicos", new
        {
            nome = "Banho e tosa", descricao = "Porte médio", duracaoMinutos = 90, intervaloAposMinutos = 15, preco = 120.50m,
        })).Esperar(HttpStatusCode.Created);
        var id = Sessao.IdDe(criado);
        Assert.Equal(120.50m, criado.Json.GetProperty("preco").GetDecimal());
        Assert.Equal(15, criado.Json.GetProperty("intervaloAposMinutos").GetInt32());
        Assert.True(criado.Json.GetProperty("ativo").GetBoolean());

        var editado = (await s.PutAsync($"/api/servicos/{id}", Servico("Banho e tosa", 60, 10, 99.90m))).Esperar(HttpStatusCode.OK);
        Assert.Equal(60, editado.Json.GetProperty("duracaoMinutos").GetInt32());

        await CriarAsync(s, "/api/servicos", Servico("Aparar unhas", 15, 0, 20m));
        (await s.PostAsync($"/api/servicos/{id}/desativar", null)).Esperar(HttpStatusCode.NoContent);

        Assert.Equal(["Aparar unhas", "Banho e tosa"], Nomes((await s.GetAsync("/api/servicos")).Json));
        Assert.Equal(["Aparar unhas"], Nomes((await s.GetAsync("/api/servicos?ativos=true")).Json));
        Assert.Equal(["Banho e tosa"], Nomes((await s.GetAsync("/api/servicos?ativos=false")).Json));

        (await s.PostAsync($"/api/servicos/{id}/ativar", null)).Esperar(HttpStatusCode.NoContent);
        Assert.True((await s.GetAsync($"/api/servicos/{id}")).Json.GetProperty("ativo").GetBoolean());
    }

    [Theory]
    [InlineData(7, 0, 10)]     // duração fora do passo de 5
    [InlineData(500, 0, 10)]   // duração acima de 8 h
    [InlineData(30, 3, 10)]    // intervalo fora do passo
    [InlineData(30, 0, -1)]    // preço negativo
    public async Task Servico_com_numeros_invalidos_e_recusado_pela_regra_da_entidade(int duracao, int intervalo, int preco)
    {
        using var s = banco.NovaSessao();
        await s.CadastrarAsync();
        var r = (await s.PostAsync("/api/servicos", Servico("Corte", duracao, intervalo, preco)))
            .Esperar(HttpStatusCode.UnprocessableEntity);
        Assert.False(string.IsNullOrEmpty(r.Texto("detail")));
    }

    // ---------------- Profissionais ----------------

    [Fact]
    public async Task Profissional_com_servicos_e_grade_semanal()
    {
        using var s = banco.NovaSessao();
        await s.CadastrarAsync();
        var corte = await CriarAsync(s, "/api/servicos", Servico("Corte"));
        var barba = await CriarAsync(s, "/api/servicos", Servico("Barba", 20));
        var id = await CriarAsync(s, "/api/profissionais", Profissional("João", "(11) 97777-6666"));

        var comServicos = (await s.PutAsync($"/api/profissionais/{id}/servicos", new { servicoIds = new[] { corte, barba, corte } }))
            .Esperar(HttpStatusCode.OK);
        Assert.Equal(2, comServicos.Json.GetProperty("servicoIds").GetArrayLength());

        // Segunda com almoço, terça corrida.
        var grade = (await s.PutAsync($"/api/profissionais/{id}/horarios", new
        {
            faixas = new object[]
            {
                new { diaSemana = 2, inicio = "09:00", fim = "18:00" },
                new { diaSemana = 1, inicio = "13:00", fim = "18:00" },
                new { diaSemana = 1, inicio = "08:00", fim = "12:00" },
            },
        })).Esperar(HttpStatusCode.OK);
        var faixas = grade.Json.GetProperty("horarios").EnumerateArray()
            .Select(f => $"{f.GetProperty("diaSemana").GetInt32()} {f.GetProperty("inicio").GetString()![..5]}-{f.GetProperty("fim").GetString()![..5]}")
            .ToArray();
        Assert.Equal(["1 08:00-12:00", "1 13:00-18:00", "2 09:00-18:00"], faixas); // em ordem

        // Trocar a lista substitui (não acumula).
        (await s.PutAsync($"/api/profissionais/{id}/servicos", new { servicoIds = new[] { barba } })).Esperar(HttpStatusCode.OK);
        (await s.PutAsync($"/api/profissionais/{id}/horarios", new { faixas = new[] { new { diaSemana = 3, inicio = "10:00", fim = "14:00" } } }))
            .Esperar(HttpStatusCode.OK);

        var detalhe = (await s.GetAsync($"/api/profissionais/{id}")).Esperar(HttpStatusCode.OK).Json;
        Assert.Equal("11977776666", detalhe.GetProperty("telefone").GetString());
        Assert.Equal([barba.ToString()], detalhe.GetProperty("servicoIds").EnumerateArray().Select(x => x.GetString()));
        Assert.Equal(1, detalhe.GetProperty("horarios").GetArrayLength());

        var lista = (await s.GetAsync("/api/profissionais")).Esperar(HttpStatusCode.OK).Json;
        Assert.Equal(barba.ToString(), lista[0].GetProperty("servicoIds")[0].GetString());
        Assert.Equal("10:00:00", lista[0].GetProperty("horarios")[0].GetProperty("inicio").GetString()); // a agenda usa a grade

        (await s.PostAsync($"/api/profissionais/{id}/desativar", null)).Esperar(HttpStatusCode.NoContent);
        Assert.Equal(0, (await s.GetAsync("/api/profissionais?ativos=true")).Json.GetArrayLength());
    }

    [Fact]
    public async Task Grade_com_faixas_sobrepostas_ou_invertidas_e_recusada_e_a_antiga_fica()
    {
        using var s = banco.NovaSessao();
        await s.CadastrarAsync();
        var id = await CriarAsync(s, "/api/profissionais", Profissional());
        (await s.PutAsync($"/api/profissionais/{id}/horarios", new { faixas = new[] { new { diaSemana = 1, inicio = "08:00", fim = "12:00" } } }))
            .Esperar(HttpStatusCode.OK);

        (await s.PutAsync($"/api/profissionais/{id}/horarios", new
        {
            faixas = new[]
            {
                new { diaSemana = 1, inicio = "08:00", fim = "12:00" },
                new { diaSemana = 1, inicio = "11:00", fim = "15:00" },
            },
        })).Esperar(HttpStatusCode.UnprocessableEntity);
        (await s.PutAsync($"/api/profissionais/{id}/horarios", new { faixas = new[] { new { diaSemana = 1, inicio = "12:00", fim = "08:00" } } }))
            .Esperar(HttpStatusCode.UnprocessableEntity);
        (await s.PutAsync($"/api/profissionais/{id}/horarios", new { faixas = new[] { new { diaSemana = 9, inicio = "08:00", fim = "12:00" } } }))
            .Esperar(HttpStatusCode.BadRequest);
        // Corpo sem a lista, ou com um item nulo: 400, não 500.
        (await s.PutAsync($"/api/profissionais/{id}/horarios", new { })).Esperar(HttpStatusCode.BadRequest);
        (await s.PutAsync($"/api/profissionais/{id}/horarios", new { faixas = new object?[] { null } })).Esperar(HttpStatusCode.BadRequest);
        (await s.PutAsync($"/api/profissionais/{id}/servicos", new { })).Esperar(HttpStatusCode.BadRequest);

        var horarios = (await s.GetAsync($"/api/profissionais/{id}")).Json.GetProperty("horarios");
        Assert.Equal(1, horarios.GetArrayLength());
    }

    [Fact]
    public async Task Servico_de_outra_empresa_nao_entra_na_lista_do_profissional()
    {
        using var a = banco.NovaSessao();
        using var b = banco.NovaSessao();
        await a.CadastrarAsync();
        await b.CadastrarAsync();
        var servicoDeB = await CriarAsync(b, "/api/servicos", Servico());
        var profissionalDeA = await CriarAsync(a, "/api/profissionais", Profissional());

        var r = (await a.PutAsync($"/api/profissionais/{profissionalDeA}/servicos", new { servicoIds = new[] { servicoDeB } }))
            .Esperar(HttpStatusCode.BadRequest);
        Assert.True(r.Json.GetProperty("errors").TryGetProperty("servicoIds", out _));
    }

    // ---------------- Permissões e isolamento ----------------

    [Fact]
    public async Task Recepcao_consulta_mas_nao_altera_servicos_nem_profissionais()
    {
        using var dono = banco.NovaSessao();
        await dono.CadastrarAsync();
        var servico = await CriarAsync(dono, "/api/servicos", Servico());
        var profissional = await CriarAsync(dono, "/api/profissionais", Profissional());
        using var recepcao = await banco.RecepcaoDeAsync(dono);

        (await recepcao.GetAsync("/api/servicos")).Esperar(HttpStatusCode.OK);
        (await recepcao.GetAsync($"/api/profissionais/{profissional}")).Esperar(HttpStatusCode.OK);

        (await recepcao.PostAsync("/api/servicos", Servico())).Esperar(HttpStatusCode.Forbidden);
        (await recepcao.PutAsync($"/api/servicos/{servico}", Servico("Outro"))).Esperar(HttpStatusCode.Forbidden);
        (await recepcao.PostAsync($"/api/servicos/{servico}/desativar", null)).Esperar(HttpStatusCode.Forbidden);
        (await recepcao.PostAsync("/api/profissionais", Profissional())).Esperar(HttpStatusCode.Forbidden);
        (await recepcao.PutAsync($"/api/profissionais/{profissional}/horarios", new { faixas = Array.Empty<object>() }))
            .Esperar(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Registros_de_outra_empresa_nao_existem_para_quem_pergunta()
    {
        using var a = banco.NovaSessao();
        using var b = banco.NovaSessao();
        await a.CadastrarAsync();
        await b.CadastrarAsync();
        var cliente = await CriarAsync(b, "/api/clientes", new { nome = "Cliente de B", telefone = "11955554444" });
        var servico = await CriarAsync(b, "/api/servicos", Servico());
        var profissional = await CriarAsync(b, "/api/profissionais", Profissional());

        (await a.GetAsync($"/api/clientes/{cliente}")).Esperar(HttpStatusCode.NotFound);
        (await a.PutAsync($"/api/clientes/{cliente}", new { nome = "Invadido", telefone = "11955554444" })).Esperar(HttpStatusCode.NotFound);
        (await a.DeleteAsync($"/api/clientes/{cliente}")).Esperar(HttpStatusCode.NotFound);
        (await a.GetAsync($"/api/servicos/{servico}")).Esperar(HttpStatusCode.NotFound);
        (await a.PutAsync($"/api/servicos/{servico}", Servico("Invadido"))).Esperar(HttpStatusCode.NotFound);
        (await a.PostAsync($"/api/servicos/{servico}/desativar", null)).Esperar(HttpStatusCode.NotFound);
        (await a.GetAsync($"/api/profissionais/{profissional}")).Esperar(HttpStatusCode.NotFound);
        (await a.PutAsync($"/api/profissionais/{profissional}/servicos", new { servicoIds = Array.Empty<Guid>() })).Esperar(HttpStatusCode.NotFound);

        Assert.Equal(0, (await a.GetAsync("/api/clientes")).Json.GetProperty("total").GetInt32());
        Assert.Equal(0, (await a.GetAsync("/api/servicos")).Json.GetArrayLength());
        Assert.Equal(0, (await a.GetAsync("/api/profissionais")).Json.GetArrayLength());

        // Nada mudou em B.
        Assert.Equal("Cliente de B", (await b.GetAsync($"/api/clientes/{cliente}")).Texto("nome"));
        Assert.True((await b.GetAsync($"/api/servicos/{servico}")).Json.GetProperty("ativo").GetBoolean());
    }

    [Fact]
    public async Task Corpo_ausente_ou_json_malformado_da_400_e_nao_500()
    {
        using var s = banco.NovaSessao();
        await s.CadastrarAsync();
        (await s.PostAsync("/api/clientes", null)).Esperar(HttpStatusCode.BadRequest);

        using var pedido = new HttpRequestMessage(HttpMethod.Post, "/api/servicos")
        {
            Content = new StringContent("{\"nome\": \"Corte\", ", System.Text.Encoding.UTF8, "application/json"),
        };
        pedido.Headers.Authorization = new("Bearer", s.TokenAcesso);
        var r = await s.Http.SendAsync(pedido, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Cadastros_exigem_login()
    {
        using var anonimo = banco.NovaSessao();
        foreach (var url in new[] { "/api/clientes", "/api/servicos", "/api/profissionais" })
            (await anonimo.GetAsync(url)).Esperar(HttpStatusCode.Unauthorized);
    }

    private static string[] Nomes(JsonElement lista) =>
        [.. lista.EnumerateArray().Select(x => x.GetProperty("nome").GetString()!)];
}
