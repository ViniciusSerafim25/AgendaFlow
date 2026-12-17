using System.Net;
using AgendaFlow.Domain.Agenda;
using AgendaFlow.Domain.Clientes;
using AgendaFlow.Domain.Profissionais;
using AgendaFlow.Domain.Servicos;
using AgendaFlow.IntegrationTests.Infra;

namespace AgendaFlow.IntegrationTests;

/// <summary>
/// Empresa em São Paulo (UTC-3) com agendamentos em março de 2026 e um na virada de fevereiro: 28/02 às 23:30 no
/// horário da empresa já é 01/03 em UTC, e tem que contar em fevereiro.
/// </summary>
public sealed class DashboardTests(BancoDeTeste banco)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly TimeSpan Sp = TimeSpan.FromHours(-3);
    private static DateTimeOffset Local(int mes, int dia, int hora, int minuto = 0) => new(2026, mes, dia, hora, minuto, 0, Sp);

    private sealed record Dados(Sessao Dono, Guid Cliente, Guid Ana, Guid Joao) : IDisposable
    {
        public void Dispose() => Dono.Dispose();
    }

    private async Task<Dados> CriarAsync()
    {
        var dono = banco.NovaSessao();
        await dono.CadastrarAsync();
        var agora = DateTimeOffset.UtcNow;
        var e = dono.EmpresaId;

        await using var db = banco.Contexto(e);
        var corte = new Servico(e, "Corte", 30, 45m);
        var barba = new Servico(e, "Barba", 30, 30m);
        var ana = new Profissional(e, "Ana");
        var joao = new Profissional(e, "João");
        var cliente = new Cliente(e, "Maria", "11988887777", null, agora);
        db.AddRange(corte, barba, ana, joao, cliente);
        await db.SaveChangesAsync(Ct);

        Agendamento Novo(Profissional p, Servico s, DateTimeOffset inicio, OrigemAgendamento origem = OrigemAgendamento.Painel) =>
            new(e, cliente.Id, p.Id, s, inicio, origem, jaConfirmado: origem == OrigemAgendamento.Painel, null, inicio.AddDays(-1));

        var fevereiro = Novo(ana, corte, Local(2, 28, 23, 30));
        fevereiro.Concluir(agora);
        var concluido = Novo(ana, corte, Local(3, 1, 0, 30));
        concluido.Concluir(agora);
        var falta = Novo(ana, corte, Local(3, 10, 10));
        falta.MarcarFalta(agora);
        var cancelado = Novo(joao, corte, Local(3, 11, 10));
        cancelado.Cancelar("Imprevisto", agora);
        var confirmado = Novo(ana, corte, Local(3, 31, 20, 59)); // 23:59 UTC, ainda março nos dois
        var pendente = Novo(joao, barba, Local(3, 20, 15), OrigemAgendamento.PaginaPublica);
        db.AddRange(fevereiro, concluido, falta, cancelado, confirmado, pendente);
        await db.SaveChangesAsync(Ct);

        return new Dados(dono, cliente.Id, ana.Id, joao.Id);
    }

    [Fact]
    public async Task Numeros_do_mes_contam_pelo_horario_da_empresa_e_comparam_com_o_anterior()
    {
        using var d = await CriarAsync();
        var r = (await d.Dono.GetAsync("/api/dashboard/mes?mes=2026-03")).Esperar(HttpStatusCode.OK).Json;
        Assert.Equal("2026-03", r.GetProperty("mes").GetString());

        var marco = r.GetProperty("atual");
        Assert.Equal(5, marco.GetProperty("total").GetInt32());
        Assert.Equal(1, marco.GetProperty("concluidos").GetInt32());
        Assert.Equal(1, marco.GetProperty("faltas").GetInt32());
        Assert.Equal(1, marco.GetProperty("cancelados").GetInt32());
        Assert.Equal(2, marco.GetProperty("emAberto").GetInt32());
        Assert.Equal(45m, marco.GetProperty("faturamentoRealizado").GetDecimal());
        Assert.Equal(75m, marco.GetProperty("faturamentoEmAberto").GetDecimal()); // corte 45 + barba 30
        Assert.Equal(1, marco.GetProperty("daPaginaPublica").GetInt32());
        Assert.Equal(4, marco.GetProperty("doPainel").GetInt32());

        var fevereiro = r.GetProperty("anterior");
        Assert.Equal(1, fevereiro.GetProperty("total").GetInt32());
        Assert.Equal(45m, fevereiro.GetProperty("faturamentoRealizado").GetDecimal());

        var profissionais = r.GetProperty("profissionais").EnumerateArray().ToArray();
        Assert.Equal(["Ana", "João"], profissionais.Select(p => p.GetProperty("nome").GetString()));
        Assert.Equal([3, 1], profissionais.Select(p => p.GetProperty("atendimentos").GetInt32())); // cancelado não conta
        Assert.Equal([45m, 0m], profissionais.Select(p => p.GetProperty("faturamento").GetDecimal()));

        var servicos = r.GetProperty("servicos").EnumerateArray().ToArray();
        Assert.Equal(["Corte", "Barba"], servicos.Select(s => s.GetProperty("nome").GetString()));
        Assert.Equal([3, 1], servicos.Select(s => s.GetProperty("agendamentos").GetInt32()));
    }

    [Fact]
    public async Task Mes_invalido_da_400_e_outra_empresa_nao_ve_os_numeros()
    {
        using var d = await CriarAsync();
        (await d.Dono.GetAsync("/api/dashboard/mes?mes=marco")).Esperar(HttpStatusCode.BadRequest);
        Assert.Matches(@"^\d{4}-\d{2}$", (await d.Dono.GetAsync("/api/dashboard/mes")).Esperar(HttpStatusCode.OK).Texto("mes")!);

        using var outra = banco.NovaSessao();
        await outra.CadastrarAsync();
        var r = (await outra.GetAsync("/api/dashboard/mes?mes=2026-03")).Esperar(HttpStatusCode.OK).Json;
        Assert.Equal(0, r.GetProperty("atual").GetProperty("total").GetInt32());
        Assert.Empty(r.GetProperty("profissionais").EnumerateArray());
    }

    [Fact]
    public async Task Pendentes_lista_so_os_pedidos_esperando_confirmacao()
    {
        using var d = await CriarAsync();
        using var recepcao = await banco.RecepcaoDeAsync(d.Dono);
        var r = (await recepcao.GetAsync("/api/agendamentos/pendentes")).Esperar(HttpStatusCode.OK).Json;
        Assert.Equal(1, r.GetProperty("total").GetInt32());
        var item = r.GetProperty("itens").EnumerateArray().Single();
        Assert.Equal("Pendente", item.GetProperty("status").GetString());
        Assert.Equal("PaginaPublica", item.GetProperty("origem").GetString());
        Assert.Equal("2026-03-20T15:00:00", item.GetProperty("inicio").GetString());
    }

    [Fact]
    public async Task Historico_do_cliente_resume_e_pagina_do_mais_recente_para_o_mais_antigo()
    {
        using var d = await CriarAsync();
        var r = (await d.Dono.GetAsync($"/api/clientes/{d.Cliente}/agendamentos?tamanho=4")).Esperar(HttpStatusCode.OK).Json;

        var resumo = r.GetProperty("resumo");
        Assert.Equal(2, resumo.GetProperty("atendimentos").GetInt32());
        Assert.Equal(1, resumo.GetProperty("faltas").GetInt32());
        Assert.Equal(1, resumo.GetProperty("cancelados").GetInt32());
        Assert.Equal(90m, resumo.GetProperty("totalGasto").GetDecimal());
        Assert.Equal("2026-03-01T00:30:00", resumo.GetProperty("ultimoAtendimento").GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, resumo.GetProperty("proximoAgendamento").ValueKind);

        var pagina = r.GetProperty("agendamentos");
        Assert.Equal(6, pagina.GetProperty("total").GetInt32());
        var itens = pagina.GetProperty("itens").EnumerateArray().ToArray();
        Assert.Equal(4, itens.Length);
        Assert.Equal("2026-03-31T20:59:00", itens[0].GetProperty("inicio").GetString());
        Assert.Equal("Confirmado", itens[0].GetProperty("status").GetString());
        Assert.Equal("Barba", itens[1].GetProperty("servicoNome").GetString());
        Assert.Equal("João", itens[1].GetProperty("profissionalNome").GetString());

        var ultimaPagina = (await d.Dono.GetAsync($"/api/clientes/{d.Cliente}/agendamentos?tamanho=4&pagina=2")).Json;
        Assert.Equal("2026-02-28T23:30:00", ultimaPagina.GetProperty("agendamentos").GetProperty("itens").EnumerateArray().Last()
            .GetProperty("inicio").GetString());

        using var outra = banco.NovaSessao();
        await outra.CadastrarAsync();
        (await outra.GetAsync($"/api/clientes/{d.Cliente}/agendamentos")).Esperar(HttpStatusCode.NotFound);
    }
}
