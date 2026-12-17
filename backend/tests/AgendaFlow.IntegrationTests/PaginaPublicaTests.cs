using System.Net;
using System.Text.Json;
using AgendaFlow.IntegrationTests.Infra;
using Microsoft.EntityFrameworkCore;

namespace AgendaFlow.IntegrationTests;

public sealed class PaginaPublicaTests(BancoDeTeste banco)
{
    private static readonly DateOnly Dia = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(7);
    private static string Hora(string hhmm, DateOnly? dia = null) => $"{(dia ?? Dia):yyyy-MM-dd}T{hhmm}";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Empresa com um serviço de 30 min + 10 de intervalo e dois profissionais com grade 09–12 e 13–18 todos os dias.</summary>
    private sealed record Empresa(Sessao Dono, string Slug, Guid Servico, Guid Ana, Guid Joao) : IDisposable
    {
        public string Url(string resto = "") => $"/api/publico/{Slug}{resto}";
        public void Dispose() => Dono.Dispose();
    }

    private async Task<Empresa> CriarEmpresaAsync()
    {
        var dono = banco.NovaSessao();
        var slug = (await dono.CadastrarAsync()).Esperar(HttpStatusCode.Created).Json
            .GetProperty("usuario").GetProperty("empresa").GetProperty("slug").GetString()!;
        var servico = Sessao.IdDe((await dono.PostAsync("/api/servicos", new
        {
            nome = "Corte", descricao = "Na tesoura", duracaoMinutos = 30, intervaloAposMinutos = 10, preco = 50m,
        })).Esperar(HttpStatusCode.Created));
        var faixas = Enumerable.Range(0, 7).SelectMany(d => new object[]
        {
            new { diaSemana = d, inicio = "09:00", fim = "12:00" },
            new { diaSemana = d, inicio = "13:00", fim = "18:00" },
        }).ToArray();

        async Task<Guid> Profissional(string nome)
        {
            var id = Sessao.IdDe((await dono.PostAsync("/api/profissionais", new { nome, email = (string?)null, telefone = (string?)null }))
                .Esperar(HttpStatusCode.Created));
            (await dono.PutAsync($"/api/profissionais/{id}/servicos", new { servicoIds = new[] { servico } })).Esperar(HttpStatusCode.OK);
            (await dono.PutAsync($"/api/profissionais/{id}/horarios", new { faixas })).Esperar(HttpStatusCode.OK);
            return id;
        }

        return new Empresa(dono, slug, servico, await Profissional("Ana"), await Profissional("João"));
    }

    private static object Pedido(Empresa e, string inicio, Guid? profissionalId = null, string telefone = "11988887777", string nome = "Maria Cliente") =>
        new { servicoId = e.Servico, profissionalId, inicio, nome, telefone, email = (string?)null, observacoes = (string?)null };

    private async Task AjustarEmpresaAsync(Empresa e, Action<Domain.Empresas.Empresa> ajuste)
    {
        await using var db = banco.Contexto(e.Dono.EmpresaId);
        var empresa = await db.Empresas.SingleAsync(x => x.Id == e.Dono.EmpresaId, Ct);
        ajuste(empresa);
        await db.SaveChangesAsync(Ct);
    }

    private static async Task<JsonElement[]> AgendaDoDiaAsync(Empresa e, DateOnly? dia = null) =>
        [.. (await e.Dono.GetAsync($"/api/agendamentos?de={dia ?? Dia:yyyy-MM-dd}&ate={dia ?? Dia:yyyy-MM-dd}")).Esperar(HttpStatusCode.OK).Json.EnumerateArray()];

    private static string[] Textos(JsonElement lista, string propriedade) =>
        [.. lista.GetProperty(propriedade).EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString()! : x.ToString())];

    // ---------------- Fluxo principal ----------------

    [Fact]
    public async Task Cliente_ve_a_vitrine_escolhe_dia_e_horario_e_marca_sem_login()
    {
        using var e = await CriarEmpresaAsync();
        using var visitante = banco.NovaSessao();

        var pagina = (await visitante.GetAsync(e.Url())).Esperar(HttpStatusCode.OK).Json;
        Assert.Equal(e.Slug, pagina.GetProperty("slug").GetString());
        var servico = pagina.GetProperty("servicos").EnumerateArray().Single();
        Assert.Equal("Na tesoura", servico.GetProperty("descricao").GetString());
        Assert.False(servico.TryGetProperty("intervaloAposMinutos", out _)); // interno da agenda
        Assert.Equal(["Ana", "João"], pagina.GetProperty("profissionais").EnumerateArray().Select(p => p.GetProperty("nome").GetString()));
        Assert.Equal(60, pagina.GetProperty("antecedenciaMinimaMinutos").GetInt32());

        var dias = (await visitante.GetAsync(e.Url($"/dias?servicoId={e.Servico}&de={Dia:yyyy-MM-dd}&ate={Dia.AddDays(6):yyyy-MM-dd}"))).Esperar(HttpStatusCode.OK).Json;
        Assert.Equal(7, dias.GetProperty("dias").GetArrayLength());

        var horarios = Textos((await visitante.GetAsync(e.Url($"/horarios?servicoId={e.Servico}&data={Dia:yyyy-MM-dd}"))).Esperar(HttpStatusCode.OK).Json, "horarios");
        Assert.Equal("09:00", horarios[0]);
        Assert.Equal("17:30", horarios[^1]);

        var marcado = (await visitante.PostAsync(e.Url("/agendamentos"), Pedido(e, Hora("10:00")))).Esperar(HttpStatusCode.Created);
        var codigo = marcado.Texto("codigo")!;
        Assert.Equal(24, codigo.Length);
        var agendamento = marcado.Json.GetProperty("agendamento");
        Assert.Equal("Pendente", agendamento.GetProperty("status").GetString()); // sem confirmação automática
        Assert.Equal(Hora("10:00:00"), agendamento.GetProperty("inicio").GetString());
        Assert.True(agendamento.GetProperty("podeCancelar").GetBoolean());
        Assert.DoesNotContain("Maria", marcado.Json.ToString()); // nada do cliente volta na resposta

        // A recepção vê no painel, pendente e com a origem.
        var noPainel = Assert.Single(await AgendaDoDiaAsync(e));
        Assert.Equal("PaginaPublica", noPainel.GetProperty("origem").GetString());
        Assert.Equal("Pendente", noPainel.GetProperty("status").GetString());
        Assert.Equal("Maria Cliente", noPainel.GetProperty("clienteNome").GetString());

        // O link do cliente mostra o mesmo agendamento.
        var peloLink = (await visitante.GetAsync(e.Url($"/agendamentos/{codigo}"))).Esperar(HttpStatusCode.OK);
        Assert.Equal(Hora("10:00:00"), peloLink.Texto("inicio"));
        Assert.Equal("Corte", peloLink.Texto("servicoNome"));

        // O horário saiu da lista (para os dois profissionais juntos, ainda sobra o outro).
        var depois = Textos((await visitante.GetAsync(e.Url($"/horarios?servicoId={e.Servico}&data={Dia:yyyy-MM-dd}&profissionalId={noPainel.GetProperty("profissionalId").GetGuid()}"))).Json, "horarios");
        Assert.DoesNotContain("10:00", depois);
    }

    [Fact]
    public async Task Telefone_ja_cadastrado_vai_para_o_mesmo_cliente_sem_alterar_nem_mostrar_os_dados_dele()
    {
        using var e = await CriarEmpresaAsync();
        (await e.Dono.PostAsync("/api/clientes", new { nome = "Maria Original", telefone = "11988887777", email = "maria@teste.dev", observacoes = (string?)null }))
            .Esperar(HttpStatusCode.Created);

        using var visitante = banco.NovaSessao();
        var marcado = (await visitante.PostAsync(e.Url("/agendamentos"),
            Pedido(e, Hora("10:00"), telefone: "(11) 98888-7777", nome: "Outro Nome"))).Esperar(HttpStatusCode.Created);
        Assert.DoesNotContain("Original", marcado.Json.ToString());

        Assert.Equal("Maria Original", Assert.Single(await AgendaDoDiaAsync(e)).GetProperty("clienteNome").GetString());
        var clientes = (await e.Dono.GetAsync("/api/clientes")).Json.GetProperty("itens");
        var cliente = Assert.Single(clientes.EnumerateArray());
        Assert.Equal("Maria Original", cliente.GetProperty("nome").GetString());
        Assert.Equal("maria@teste.dev", cliente.GetProperty("email").GetString());
    }

    [Fact]
    public async Task Qualquer_profissional_divide_o_trabalho_e_o_terceiro_no_mesmo_horario_recebe_409()
    {
        using var e = await CriarEmpresaAsync();
        // Ana já tem um atendimento no dia: o primeiro "qualquer um" vai para o João.
        (await e.Dono.PostAsync("/api/agendamentos", new
        {
            clienteId = Sessao.IdDe((await e.Dono.PostAsync("/api/clientes", new { nome = "Outra", telefone = "11911112222", email = (string?)null, observacoes = (string?)null })).Esperar(HttpStatusCode.Created)),
            profissionalId = e.Ana, servicoId = e.Servico, inicio = Hora("15:00"), observacoes = (string?)null, encaixe = false,
        })).Esperar(HttpStatusCode.Created);

        using var visitante = banco.NovaSessao();
        var primeiro = (await visitante.PostAsync(e.Url("/agendamentos"), Pedido(e, Hora("10:00")))).Esperar(HttpStatusCode.Created);
        Assert.Equal("João", primeiro.Json.GetProperty("agendamento").GetProperty("profissionalNome").GetString());
        var segundo = (await visitante.PostAsync(e.Url("/agendamentos"), Pedido(e, Hora("10:00"), telefone: "11933334444"))).Esperar(HttpStatusCode.Created);
        Assert.Equal("Ana", segundo.Json.GetProperty("agendamento").GetProperty("profissionalNome").GetString());

        var terceiro = (await visitante.PostAsync(e.Url("/agendamentos"), Pedido(e, Hora("10:00"), telefone: "11955556666"))).Esperar(HttpStatusCode.Conflict);
        Assert.Contains("ocupado", terceiro.Texto("detail"));
        Assert.DoesNotContain("10:00", Textos((await visitante.GetAsync(e.Url($"/horarios?servicoId={e.Servico}&data={Dia:yyyy-MM-dd}"))).Json, "horarios"));
    }

    [Fact]
    public async Task Dez_pedidos_simultaneos_no_mesmo_horario_marcam_so_um()
    {
        using var e = await CriarEmpresaAsync();
        using var visitante = banco.NovaSessao();
        var respostas = await Task.WhenAll(Enumerable.Range(0, 10).Select(i =>
            visitante.PostAsync(e.Url("/agendamentos"), Pedido(e, Hora("11:00"), e.Ana, telefone: $"119{i:D8}"))));
        Assert.Single(respostas, r => r.Status == HttpStatusCode.Created);
        Assert.All(respostas.Where(r => r.Status != HttpStatusCode.Created), r => r.Esperar(HttpStatusCode.Conflict));
        Assert.Single(await AgendaDoDiaAsync(e));
    }

    // ---------------- Regras da página pública ----------------

    [Fact]
    public async Task Antecedencia_janela_e_grade_valem_na_pagina_publica()
    {
        using var e = await CriarEmpresaAsync();
        await AjustarEmpresaAsync(e, x => x.DefinirJanelaPublica(antecedenciaMinimaMinutos: 120, janelaMaximaDias: 10));
        using var visitante = banco.NovaSessao();

        var pagina = (await visitante.GetAsync(e.Url())).Json;
        var primeiro = DateOnly.Parse(pagina.GetProperty("primeiroDia").GetString()!);
        Assert.Equal(primeiro.AddDays(10), DateOnly.Parse(pagina.GetProperty("ultimoDia").GetString()!));

        // Depois da janela: sem dias, sem horários e marcação recusada.
        var longe = Dia.AddDays(10);
        Assert.Equal(0, (await visitante.GetAsync(e.Url($"/dias?servicoId={e.Servico}&de={longe:yyyy-MM-dd}&ate={longe.AddDays(5):yyyy-MM-dd}"))).Json.GetProperty("dias").GetArrayLength());
        Assert.Empty(Textos((await visitante.GetAsync(e.Url($"/horarios?servicoId={e.Servico}&data={longe:yyyy-MM-dd}"))).Json, "horarios"));
        var foraDaJanela = (await visitante.PostAsync(e.Url("/agendamentos"), Pedido(e, Hora("10:00", longe)))).Esperar(HttpStatusCode.UnprocessableEntity);
        Assert.Contains("10 dias", foraDaJanela.Texto("detail"));

        // Antes da antecedência mínima (daqui a 30 min): recusado, mesmo que o painel aceitasse.
        var agora = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "America/Sao_Paulo").AddMinutes(35);
        var emCimaDaHora = agora.AddMinutes(-(agora.Minute % 5)).ToString("yyyy-MM-dd'T'HH:mm");
        var cedo = (await visitante.PostAsync(e.Url("/agendamentos"), Pedido(e, emCimaDaHora))).Esperar(HttpStatusCode.UnprocessableEntity);
        Assert.Contains("antecedência", cedo.Texto("detail"));

        // Fora da grade: só o painel faz encaixe.
        (await visitante.PostAsync(e.Url("/agendamentos"), Pedido(e, Hora("12:00")))).Esperar(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Com_confirmacao_automatica_ja_entra_confirmado()
    {
        using var e = await CriarEmpresaAsync();
        await AjustarEmpresaAsync(e, x => x.ConfirmacaoAutomatica = true);
        using var visitante = banco.NovaSessao();
        var marcado = (await visitante.PostAsync(e.Url("/agendamentos"), Pedido(e, Hora("10:00"), e.Ana))).Esperar(HttpStatusCode.Created);
        Assert.Equal("Confirmado", marcado.Json.GetProperty("agendamento").GetProperty("status").GetString());
    }

    [Fact]
    public async Task Pedido_invalido_e_400()
    {
        using var e = await CriarEmpresaAsync();
        using var visitante = banco.NovaSessao();
        var r = (await visitante.PostAsync(e.Url("/agendamentos"), Pedido(e, Hora("10:00"), telefone: "123", nome: " "))).Esperar(HttpStatusCode.BadRequest);
        Assert.True(r.Json.GetProperty("errors").TryGetProperty("telefone", out _));
        Assert.True(r.Json.GetProperty("errors").TryGetProperty("nome", out _));
        (await visitante.PostAsync(e.Url("/agendamentos"), Pedido(e, $"{Dia:yyyy-MM-dd}T10:00:00Z"))).Esperar(HttpStatusCode.BadRequest);
        Assert.Empty(await AgendaDoDiaAsync(e));
    }

    // ---------------- Link do cliente ----------------

    [Fact]
    public async Task Cliente_cancela_pelo_link_e_o_horario_volta_a_ficar_livre()
    {
        using var e = await CriarEmpresaAsync();
        using var visitante = banco.NovaSessao();
        var codigo = (await visitante.PostAsync(e.Url("/agendamentos"), Pedido(e, Hora("10:00"), e.Ana))).Esperar(HttpStatusCode.Created).Texto("codigo")!;

        var cancelado = (await visitante.PostAsync(e.Url($"/agendamentos/{codigo}/cancelar"), null)).Esperar(HttpStatusCode.OK);
        Assert.Equal("Cancelado", cancelado.Texto("status"));
        Assert.False(cancelado.Json.GetProperty("podeCancelar").GetBoolean());
        Assert.Contains("10:00", Textos((await visitante.GetAsync(e.Url($"/horarios?servicoId={e.Servico}&data={Dia:yyyy-MM-dd}&profissionalId={e.Ana}"))).Json, "horarios"));
        Assert.Equal("Cancelado pelo cliente.", Assert.Single(await AgendaDoDiaAsync(e)).GetProperty("motivoCancelamento").GetString());

        (await visitante.PostAsync(e.Url($"/agendamentos/{codigo}/cancelar"), null)).Esperar(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Fora_do_prazo_o_link_nao_cancela()
    {
        using var e = await CriarEmpresaAsync();
        using var visitante = banco.NovaSessao();
        var depoisDeAmanha = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        var codigo = (await visitante.PostAsync(e.Url("/agendamentos"), Pedido(e, Hora("10:00", depoisDeAmanha), e.Ana))).Esperar(HttpStatusCode.Created).Texto("codigo")!;

        await AjustarEmpresaAsync(e, x => x.DefinirJanelaPublica(antecedenciaMinimaMinutos: 60 * 24 * 7, janelaMaximaDias: 30));
        Assert.False((await visitante.GetAsync(e.Url($"/agendamentos/{codigo}"))).Json.GetProperty("podeCancelar").GetBoolean());
        var r = (await visitante.PostAsync(e.Url($"/agendamentos/{codigo}/cancelar"), null)).Esperar(HttpStatusCode.UnprocessableEntity);
        Assert.Contains("Fale com a empresa", r.Texto("detail"));
    }

    [Fact]
    public async Task Codigo_errado_ou_de_outra_empresa_e_404()
    {
        using var a = await CriarEmpresaAsync();
        using var b = await CriarEmpresaAsync();
        using var visitante = banco.NovaSessao();
        var codigoDeA = (await visitante.PostAsync(a.Url("/agendamentos"), Pedido(a, Hora("10:00"), a.Ana))).Esperar(HttpStatusCode.Created).Texto("codigo")!;

        (await visitante.GetAsync(b.Url($"/agendamentos/{codigoDeA}"))).Esperar(HttpStatusCode.NotFound);
        (await visitante.PostAsync(b.Url($"/agendamentos/{codigoDeA}/cancelar"), null)).Esperar(HttpStatusCode.NotFound);
        (await visitante.GetAsync(a.Url("/agendamentos/AAAAAAAAAAAAAAAAAAAAAAAA"))).Esperar(HttpStatusCode.NotFound); // formato certo, não existe
        (await visitante.GetAsync(a.Url("/agendamentos/curto"))).Esperar(HttpStatusCode.NotFound);
        Assert.Equal("Pendente", (await visitante.GetAsync(a.Url($"/agendamentos/{codigoDeA}"))).Texto("status"));
    }

    // ---------------- Isolamento e abuso ----------------

    [Fact]
    public async Task Endereco_inexistente_e_404_e_dados_de_outra_empresa_nao_servem()
    {
        using var a = await CriarEmpresaAsync();
        using var b = await CriarEmpresaAsync();
        using var visitante = banco.NovaSessao();

        (await visitante.GetAsync("/api/publico/nao-existe-mesmo")).Esperar(HttpStatusCode.NotFound);
        // Serviço e profissional da empresa A pelo endereço da B.
        (await visitante.GetAsync(b.Url($"/horarios?servicoId={a.Servico}&data={Dia:yyyy-MM-dd}"))).Esperar(HttpStatusCode.NotFound);
        (await visitante.PostAsync(b.Url("/agendamentos"), Pedido(a, Hora("10:00")))).Esperar(HttpStatusCode.NotFound);
        (await visitante.PostAsync(b.Url("/agendamentos"), new
        {
            servicoId = b.Servico, profissionalId = a.Ana, inicio = Hora("10:00"), nome = "X Y", telefone = "11988887777", email = (string?)null, observacoes = (string?)null,
        })).Esperar(HttpStatusCode.NotFound);
        Assert.Empty(await AgendaDoDiaAsync(a));
        Assert.Empty(await AgendaDoDiaAsync(b));
    }

    [Fact]
    public async Task Dono_logado_abrindo_a_pagina_de_outra_empresa_ve_e_marca_na_outra()
    {
        using var a = await CriarEmpresaAsync();
        using var b = await CriarEmpresaAsync();
        // O dono da B, logado, usa a página da A: vale o endereço, não o token.
        var pagina = (await b.Dono.GetAsync(a.Url())).Esperar(HttpStatusCode.OK);
        Assert.Equal(a.Slug, pagina.Texto("slug"));
        (await b.Dono.PostAsync(a.Url("/agendamentos"), Pedido(a, Hora("10:00"), a.Ana))).Esperar(HttpStatusCode.Created);
        Assert.Single(await AgendaDoDiaAsync(a));
        Assert.Empty(await AgendaDoDiaAsync(b));
        // E o painel dele continua na própria empresa.
        Assert.Equal(0, (await b.Dono.GetAsync("/api/clientes")).Json.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Limite_de_marcacoes_por_ip()
    {
        using var e = await CriarEmpresaAsync();
        await using var api = new ApiDeTeste(banco.Conexao, publicoPorMinuto: 2);
        using var visitante = banco.NovaSessao(api);
        (await visitante.PostAsync(e.Url("/agendamentos"), Pedido(e, Hora("09:00"), e.Ana))).Esperar(HttpStatusCode.Created);
        (await visitante.PostAsync(e.Url("/agendamentos"), Pedido(e, Hora("10:00"), e.Ana))).Esperar(HttpStatusCode.Created);
        (await visitante.PostAsync(e.Url("/agendamentos"), Pedido(e, Hora("11:00"), e.Ana))).Esperar(HttpStatusCode.TooManyRequests);
        (await visitante.GetAsync(e.Url())).Esperar(HttpStatusCode.OK); // consultar continua
    }
}
