using System.Net;
using System.Text.Json;
using AgendaFlow.IntegrationTests.Infra;
using Microsoft.EntityFrameworkCore;

namespace AgendaFlow.IntegrationTests;

public sealed class AgendaTests(BancoDeTeste banco)
{
    /// <summary>Um dia útil qualquer daqui a uma semana (a grade cobre todos os dias, então o dia da semana não importa).</summary>
    private static readonly DateOnly Dia = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(7);

    private static string Hora(string hhmm, DateOnly? dia = null) => $"{(dia ?? Dia):yyyy-MM-dd}T{hhmm}";

    /// <summary>Empresa com um cliente, um serviço de 30 min + 10 de intervalo e profissionais com grade 09–12 e 13–18 todos os dias.</summary>
    private sealed record Agenda(Sessao Dono, Guid Cliente, Guid Servico, Guid[] Profissionais) : IDisposable
    {
        public Guid Profissional => Profissionais[0];

        public Task<Resposta> MarcarAsync(string inicio, Guid? profissional = null, bool encaixe = false, Sessao? como = null) =>
            (como ?? Dono).PostAsync("/api/agendamentos", new
            {
                clienteId = Cliente, profissionalId = profissional ?? Profissional, servicoId = Servico,
                inicio, observacoes = (string?)null, encaixe,
            });

        public async Task<string[]> LivresAsync(Guid? profissional = null)
        {
            var r = (await Dono.GetAsync($"/api/disponibilidade?servicoId={Servico}&data={Dia:yyyy-MM-dd}")).Esperar(HttpStatusCode.OK);
            return r.Json.GetProperty("profissionais").EnumerateArray()
                .Single(p => p.GetProperty("profissionalId").GetGuid() == (profissional ?? Profissional))
                .GetProperty("horarios").EnumerateArray().Select(h => h.GetString()!).ToArray();
        }

        public void Dispose() => Dono.Dispose();
    }

    private async Task<Agenda> CriarAgendaAsync(int profissionais = 1)
    {
        var s = banco.NovaSessao();
        await s.CadastrarAsync();
        var cliente = Sessao.IdDe((await s.PostAsync("/api/clientes", new
        {
            nome = "Maria Cliente", telefone = "11988887777", email = (string?)null, observacoes = (string?)null,
        })).Esperar(HttpStatusCode.Created));
        var servico = Sessao.IdDe((await s.PostAsync("/api/servicos", new
        {
            nome = "Corte", descricao = (string?)null, duracaoMinutos = 30, intervaloAposMinutos = 10, preco = 50m,
        })).Esperar(HttpStatusCode.Created));

        var faixas = Enumerable.Range(0, 7).SelectMany(d => new object[]
        {
            new { diaSemana = d, inicio = "09:00", fim = "12:00" },
            new { diaSemana = d, inicio = "13:00", fim = "18:00" },
        }).ToArray();

        var ids = new Guid[profissionais];
        for (var i = 0; i < profissionais; i++)
        {
            ids[i] = Sessao.IdDe((await s.PostAsync("/api/profissionais", new { nome = $"Profissional {i + 1}", email = (string?)null, telefone = (string?)null }))
                .Esperar(HttpStatusCode.Created));
            (await s.PutAsync($"/api/profissionais/{ids[i]}/servicos", new { servicoIds = new[] { servico } })).Esperar(HttpStatusCode.OK);
            (await s.PutAsync($"/api/profissionais/{ids[i]}/horarios", new { faixas })).Esperar(HttpStatusCode.OK);
        }

        return new Agenda(s, cliente, servico, ids);
    }

    private static string Versao(Resposta r) => r.Texto("versao")!;

    // ---------------- Fluxo principal ----------------

    [Fact]
    public async Task Marca_lista_e_o_horario_some_da_disponibilidade()
    {
        using var a = await CriarAgendaAsync();
        var livresAntes = await a.LivresAsync();
        Assert.Equal("09:00", livresAntes[0]);
        Assert.Equal("17:30", livresAntes[^1]);       // 30 min de serviço cabem até 18:00; o intervalo pode passar
        Assert.DoesNotContain("11:45", livresAntes);   // não cabe antes do almoço

        var marcado = (await a.MarcarAsync(Hora("10:00"))).Esperar(HttpStatusCode.Created);
        Assert.Equal("Confirmado", marcado.Texto("status"));
        Assert.Equal("Painel", marcado.Texto("origem"));
        Assert.Equal("Maria Cliente", marcado.Texto("clienteNome"));
        Assert.Equal(Hora("10:00:00"), marcado.Texto("inicio"));
        Assert.Equal(Hora("10:30:00"), marcado.Texto("fim"));
        Assert.Equal(Hora("10:40:00"), marcado.Texto("ocupadoAte"));
        Assert.Equal(50m, marcado.Json.GetProperty("preco").GetDecimal());
        Assert.NotNull(marcado.Http.Headers.Location);

        // 30 min + 10 de intervalo: nada que encoste em 10:00–10:40.
        var livres = await a.LivresAsync();
        Assert.Contains("09:15", livres);
        Assert.DoesNotContain("09:30", livres);
        Assert.DoesNotContain("10:30", livres);
        Assert.Contains("10:45", livres);

        var lista = (await a.Dono.GetAsync($"/api/agendamentos?de={Dia:yyyy-MM-dd}&ate={Dia:yyyy-MM-dd}")).Esperar(HttpStatusCode.OK);
        Assert.Equal(Sessao.IdDe(marcado), lista.Json.EnumerateArray().Single().GetProperty("id").GetGuid());
        var outroDia = (await a.Dono.GetAsync($"/api/agendamentos?de={Dia.AddDays(1):yyyy-MM-dd}&ate={Dia.AddDays(2):yyyy-MM-dd}")).Esperar(HttpStatusCode.OK);
        Assert.Equal(0, outroDia.Json.GetArrayLength());
    }

    [Fact]
    public async Task Horario_ocupado_e_409_e_cancelar_libera()
    {
        using var a = await CriarAgendaAsync();
        var marcado = (await a.MarcarAsync(Hora("14:00"))).Esperar(HttpStatusCode.Created);

        // Começa antes e invade; começa no intervalo de depois.
        (await a.MarcarAsync(Hora("13:45"))).Esperar(HttpStatusCode.Conflict);
        (await a.MarcarAsync(Hora("14:35"))).Esperar(HttpStatusCode.Conflict);
        (await a.MarcarAsync(Hora("14:40"))).Esperar(HttpStatusCode.Created);

        var cancelado = (await a.Dono.PostAsync($"/api/agendamentos/{Sessao.IdDe(marcado)}/cancelar",
            new { versao = Versao(marcado), motivo = "Cliente pediu" })).Esperar(HttpStatusCode.OK);
        Assert.Equal("Cancelado", cancelado.Texto("status"));
        Assert.Equal("Cliente pediu", cancelado.Texto("motivoCancelamento"));

        Assert.Contains("14:00", await a.LivresAsync());
        (await a.MarcarAsync(Hora("14:00"))).Esperar(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Dez_pedidos_simultaneos_no_mesmo_horario_marcam_so_um()
    {
        using var a = await CriarAgendaAsync();
        var respostas = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => a.MarcarAsync(Hora("15:00"))));

        Assert.Single(respostas, r => r.Status == HttpStatusCode.Created);
        Assert.All(respostas.Where(r => r.Status != HttpStatusCode.Created), r => r.Esperar(HttpStatusCode.Conflict));

        var lista = (await a.Dono.GetAsync($"/api/agendamentos?de={Dia:yyyy-MM-dd}&ate={Dia:yyyy-MM-dd}")).Json;
        Assert.Equal(1, lista.GetArrayLength());
    }

    [Fact]
    public async Task Profissionais_diferentes_no_mesmo_horario_nao_se_bloqueiam()
    {
        using var a = await CriarAgendaAsync(profissionais: 5);
        var respostas = await Task.WhenAll(a.Profissionais.Select(p => a.MarcarAsync(Hora("15:00"), p)));
        Assert.All(respostas, r => r.Esperar(HttpStatusCode.Created));
    }

    [Fact]
    public async Task Remarca_para_outro_horario_e_outro_profissional_e_versao_velha_e_409()
    {
        using var a = await CriarAgendaAsync(profissionais: 2);
        var marcado = (await a.MarcarAsync(Hora("09:00"))).Esperar(HttpStatusCode.Created);
        var id = Sessao.IdDe(marcado);

        var remarcado = (await a.Dono.PutAsync($"/api/agendamentos/{id}/horario",
            new { profissionalId = a.Profissional, inicio = Hora("09:15"), versao = Versao(marcado) })).Esperar(HttpStatusCode.OK);
        Assert.Equal(Hora("09:15:00"), remarcado.Texto("inicio")); // pode "encostar" em si mesmo

        // A tela que ainda tem a versão antiga não sobrescreve.
        (await a.Dono.PutAsync($"/api/agendamentos/{id}/horario",
            new { profissionalId = a.Profissional, inicio = Hora("16:00"), versao = Versao(marcado) })).Esperar(HttpStatusCode.Conflict);

        var outro = a.Profissionais[1];
        var trocado = (await a.Dono.PutAsync($"/api/agendamentos/{id}/horario",
            new { profissionalId = outro, inicio = Hora("16:00"), versao = Versao(remarcado) })).Esperar(HttpStatusCode.OK);
        Assert.Equal(outro, trocado.Json.GetProperty("profissionalId").GetGuid());
        Assert.Equal("Profissional 2", trocado.Texto("profissionalNome"));
        Assert.Equal(Hora("16:30:00"), trocado.Texto("fim"));

        Assert.Contains("09:15", await a.LivresAsync()); // o primeiro ficou livre
        Assert.DoesNotContain("16:00", await a.LivresAsync(outro));

        // Remarcar por cima de outro agendamento → 409.
        (await a.MarcarAsync(Hora("11:00"), outro)).Esperar(HttpStatusCode.Created);
        (await a.Dono.PutAsync($"/api/agendamentos/{id}/horario",
            new { profissionalId = outro, inicio = Hora("11:00"), versao = Versao(trocado) })).Esperar(HttpStatusCode.Conflict);
    }

    // ---------------- Regras ----------------

    [Fact]
    public async Task Fora_do_expediente_e_422_e_encaixe_permite()
    {
        using var a = await CriarAgendaAsync();
        (await a.MarcarAsync(Hora("12:00"))).Esperar(HttpStatusCode.UnprocessableEntity); // almoço
        (await a.MarcarAsync(Hora("17:45"))).Esperar(HttpStatusCode.UnprocessableEntity); // não cabe até 18:00
        (await a.MarcarAsync(Hora("19:00"))).Esperar(HttpStatusCode.UnprocessableEntity);

        (await a.MarcarAsync(Hora("19:00"), encaixe: true)).Esperar(HttpStatusCode.Created);
        // Encaixe pula a grade, mas nunca outro agendamento.
        (await a.MarcarAsync(Hora("19:15"), encaixe: true)).Esperar(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Horario_no_passado_e_422_e_concluir_exige_que_tenha_comecado()
    {
        using var a = await CriarAgendaAsync();
        var ontem = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2);
        (await a.MarcarAsync(Hora("10:00", ontem), encaixe: true)).Esperar(HttpStatusCode.UnprocessableEntity);

        // Lançar o que acabou de acontecer (até 30 min atrás) é permitido.
        var agoraLocal = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "America/Sao_Paulo").AddMinutes(-10);
        agoraLocal = agoraLocal.AddMinutes(-(agoraLocal.Minute % 5)).AddSeconds(-agoraLocal.Second).AddMilliseconds(-agoraLocal.Millisecond);
        var recente = (await a.MarcarAsync(agoraLocal.ToString("yyyy-MM-dd'T'HH:mm"), encaixe: true)).Esperar(HttpStatusCode.Created);
        var concluido = (await a.Dono.PostAsync($"/api/agendamentos/{Sessao.IdDe(recente)}/concluir", new { versao = Versao(recente) }))
            .Esperar(HttpStatusCode.OK);
        Assert.Equal("Concluido", concluido.Texto("status"));

        var futuro = (await a.MarcarAsync(Hora("10:00"))).Esperar(HttpStatusCode.Created);
        (await a.Dono.PostAsync($"/api/agendamentos/{Sessao.IdDe(futuro)}/concluir", new { versao = Versao(futuro) }))
            .Esperar(HttpStatusCode.UnprocessableEntity);
        (await a.Dono.PostAsync($"/api/agendamentos/{Sessao.IdDe(futuro)}/falta", new { versao = Versao(futuro) }))
            .Esperar(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Pedido_invalido_e_400()
    {
        using var a = await CriarAgendaAsync();
        (await a.MarcarAsync($"{Dia:yyyy-MM-dd}T10:00:00Z")).Esperar(HttpStatusCode.BadRequest);  // com fuso
        (await a.MarcarAsync(Hora("10:03"))).Esperar(HttpStatusCode.BadRequest);                  // fora do passo de 5
        (await a.Dono.GetAsync($"/api/agendamentos?de={Dia:yyyy-MM-dd}&ate={Dia.AddDays(90):yyyy-MM-dd}")).Esperar(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Servico_que_o_profissional_nao_faz_ou_inativo_e_recusado()
    {
        using var a = await CriarAgendaAsync();
        var barba = Sessao.IdDe((await a.Dono.PostAsync("/api/servicos", new
        {
            nome = "Barba", descricao = (string?)null, duracaoMinutos = 20, intervaloAposMinutos = 0, preco = 30m,
        })).Esperar(HttpStatusCode.Created));

        (await a.Dono.PostAsync("/api/agendamentos", new
        {
            clienteId = a.Cliente, profissionalId = a.Profissional, servicoId = barba, inicio = Hora("10:00"), encaixe = false,
        })).Esperar(HttpStatusCode.UnprocessableEntity);

        (await a.Dono.PostAsync($"/api/servicos/{a.Servico}/desativar", null)).Esperar(HttpStatusCode.NoContent);
        (await a.MarcarAsync(Hora("10:00"))).Esperar(HttpStatusCode.UnprocessableEntity);
    }

    // ---------------- Bloqueios ----------------

    [Fact]
    public async Task Bloqueio_tira_horarios_impede_marcar_e_avisa_quem_ficou_por_cima()
    {
        using var a = await CriarAgendaAsync(profissionais: 2);
        var marcado = (await a.MarcarAsync(Hora("14:00"))).Esperar(HttpStatusCode.Created);

        var criado = (await a.Dono.PostAsync("/api/bloqueios", new
        {
            profissionalId = a.Profissional, inicio = Hora("13:00"), fim = Hora("16:00"), motivo = "Médico",
        })).Esperar(HttpStatusCode.Created);
        var afetados = criado.Json.GetProperty("agendamentosAfetados").EnumerateArray().ToArray();
        Assert.Equal(Sessao.IdDe(marcado), Assert.Single(afetados).GetProperty("id").GetGuid());
        Assert.Equal("Confirmado", afetados[0].GetProperty("status").GetString()); // nada é cancelado sozinho
        var bloqueioId = criado.Json.GetProperty("bloqueio").GetProperty("id").GetGuid();

        var livres = await a.LivresAsync();
        Assert.DoesNotContain("13:00", livres);
        Assert.DoesNotContain("15:45", livres);
        Assert.Contains("16:00", livres);
        Assert.Contains("13:00", await a.LivresAsync(a.Profissionais[1])); // o outro segue livre

        (await a.MarcarAsync(Hora("15:00"))).Esperar(HttpStatusCode.Conflict);
        (await a.MarcarAsync(Hora("15:00"), encaixe: true)).Esperar(HttpStatusCode.Conflict); // encaixe não fura bloqueio

        var lista = (await a.Dono.GetAsync($"/api/bloqueios?de={Dia:yyyy-MM-dd}&ate={Dia:yyyy-MM-dd}")).Esperar(HttpStatusCode.OK);
        Assert.Equal("Profissional 1", lista.Json.EnumerateArray().Single().GetProperty("profissionalNome").GetString());

        (await a.Dono.DeleteAsync($"/api/bloqueios/{bloqueioId}")).Esperar(HttpStatusCode.NoContent);
        (await a.MarcarAsync(Hora("15:00"))).Esperar(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Bloqueio_da_empresa_toda_vale_para_todos_os_profissionais()
    {
        using var a = await CriarAgendaAsync(profissionais: 2);
        (await a.Dono.PostAsync("/api/bloqueios", new
        {
            profissionalId = (Guid?)null, inicio = Hora("00:00"), fim = Hora("00:00", Dia.AddDays(1)), motivo = "Feriado",
        })).Esperar(HttpStatusCode.Created);

        Assert.Empty(await a.LivresAsync());
        Assert.Empty(await a.LivresAsync(a.Profissionais[1]));
        (await a.MarcarAsync(Hora("10:00"), a.Profissionais[1])).Esperar(HttpStatusCode.Conflict);

        // Filtrando por profissional, o bloqueio da empresa aparece junto.
        var lista = (await a.Dono.GetAsync($"/api/bloqueios?de={Dia:yyyy-MM-dd}&ate={Dia:yyyy-MM-dd}&profissionalId={a.Profissional}")).Json;
        Assert.Equal(JsonValueKind.Null, lista.EnumerateArray().Single().GetProperty("profissionalId").ValueKind);
    }

    // ---------------- Fuso, papéis e isolamento ----------------

    [Fact]
    public async Task Empresa_em_Manaus_guarda_o_instante_certo_em_UTC()
    {
        using var a = await CriarAgendaAsync();
        await using (var db = banco.Contexto(a.Dono.EmpresaId))
        {
            var empresa = await db.Empresas.SingleAsync(e => e.Id == a.Dono.EmpresaId, TestContext.Current.CancellationToken);
            empresa.DefinirFuso("America/Manaus"); // UTC−4, sem horário de verão
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var marcado = (await a.MarcarAsync(Hora("10:00"))).Esperar(HttpStatusCode.Created);
        Assert.Equal(Hora("10:00:00"), marcado.Texto("inicio"));
        Assert.Equal(new DateTimeOffset(Dia.ToDateTime(new TimeOnly(14, 0)), TimeSpan.Zero),
            marcado.Json.GetProperty("inicioUtc").GetDateTimeOffset());

        await using var leitura = banco.Contexto(a.Dono.EmpresaId);
        var gravado = await leitura.Agendamentos.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(TimeSpan.Zero, gravado.Inicio.Offset);
        Assert.Equal(14, gravado.Inicio.Hour);
    }

    [Fact]
    public async Task Recepcao_marca_remarca_e_bloqueia()
    {
        using var a = await CriarAgendaAsync();
        using var recepcao = await banco.RecepcaoDeAsync(a.Dono);

        var marcado = (await a.MarcarAsync(Hora("10:00"), como: recepcao)).Esperar(HttpStatusCode.Created);
        (await recepcao.PutAsync($"/api/agendamentos/{Sessao.IdDe(marcado)}/horario",
            new { profissionalId = a.Profissional, inicio = Hora("11:00"), versao = Versao(marcado) })).Esperar(HttpStatusCode.OK);
        (await recepcao.PostAsync("/api/bloqueios", new
        {
            profissionalId = a.Profissional, inicio = Hora("16:00"), fim = Hora("17:00"), motivo = (string?)null,
        })).Esperar(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Outra_empresa_nao_ve_nem_usa_os_dados()
    {
        using var a = await CriarAgendaAsync();
        var marcado = (await a.MarcarAsync(Hora("10:00"))).Esperar(HttpStatusCode.Created);
        var id = Sessao.IdDe(marcado);

        using var intrusa = banco.NovaSessao();
        await intrusa.CadastrarAsync();

        (await intrusa.GetAsync($"/api/agendamentos/{id}")).Esperar(HttpStatusCode.NotFound);
        (await intrusa.PostAsync($"/api/agendamentos/{id}/cancelar", new { versao = Versao(marcado) })).Esperar(HttpStatusCode.NotFound);
        // Ids de outra empresa no corpo do pedido: dado inválido (400), como nos cadastros.
        (await a.MarcarAsync(Hora("11:00"), como: intrusa)).Esperar(HttpStatusCode.BadRequest);
        (await intrusa.GetAsync($"/api/disponibilidade?servicoId={a.Servico}&data={Dia:yyyy-MM-dd}")).Esperar(HttpStatusCode.NotFound);
        (await intrusa.PostAsync("/api/bloqueios", new
        {
            profissionalId = a.Profissional, inicio = Hora("13:00"), fim = Hora("14:00"), motivo = (string?)null,
        })).Esperar(HttpStatusCode.BadRequest);
        Assert.Equal(0, (await intrusa.GetAsync($"/api/agendamentos?de={Dia:yyyy-MM-dd}&ate={Dia:yyyy-MM-dd}")).Json.GetArrayLength());
    }

    [Fact]
    public async Task Sem_login_e_401()
    {
        using var s = banco.NovaSessao();
        (await s.GetAsync($"/api/agendamentos?de={Dia:yyyy-MM-dd}&ate={Dia:yyyy-MM-dd}")).Esperar(HttpStatusCode.Unauthorized);
        (await s.GetAsync($"/api/disponibilidade?servicoId={Guid.NewGuid()}&data={Dia:yyyy-MM-dd}")).Esperar(HttpStatusCode.Unauthorized);
    }
}
