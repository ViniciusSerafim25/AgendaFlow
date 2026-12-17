using AgendaFlow.Application.Abstracoes;
using AgendaFlow.Application.Agenda;
using AgendaFlow.Application.Comum;
using AgendaFlow.Domain.Agenda;
using AgendaFlow.Domain.Clientes;
using AgendaFlow.Domain.Comum;
using AgendaFlow.Domain.Empresas;
using AgendaFlow.Domain.Profissionais;
using AgendaFlow.Domain.Servicos;
using Microsoft.EntityFrameworkCore;

namespace AgendaFlow.Application.Publico;

/// <summary>
/// Agendamento pelo cliente, sem login. A "empresa atual" é a do endereço (slug), então o filtro por empresa,
/// a proteção na gravação e a trava da agenda valem como no painel. A regra de horário é a mesma do painel,
/// com as regras da página pública: antecedência mínima, janela máxima e só dentro da grade.
/// </summary>
public sealed class ServicoPaginaPublica(IAppDbContext db, IEmpresaAtual empresa, ITravaDeAgenda trava, TimeProvider relogio)
{
    public const int DiasMaximosNaConsulta = 62;
    private readonly LeitorDeAgenda leitor = new(db, empresa);

    /// <summary>Id da empresa dona do endereço, ou null. As empresas não são filtradas por empresa atual.</summary>
    public static Task<Guid?> EmpresaDoSlugAsync(IAppDbContext db, string slug, CancellationToken ct) =>
        db.Empresas.Where(e => e.Slug == slug).Select(e => (Guid?)e.Id).FirstOrDefaultAsync(ct);

    public async Task<PaginaPublicaResponse> ObterAsync(CancellationToken ct)
    {
        var e = await EmpresaAsync(ct);
        var (primeiro, ultimo) = Janela(e);
        var servicos = await db.Servicos.AsNoTracking().Where(s => s.Ativo).OrderBy(s => s.Nome).ToListAsync(ct);
        var profissionais = await db.Profissionais.AsNoTracking().Include(p => p.Servicos)
            .Where(p => p.Ativo).OrderBy(p => p.Nome).ToListAsync(ct);

        // Só o que dá para agendar: serviço que alguém ativo faz, profissional que faz algum serviço ativo.
        var ativos = servicos.Select(s => s.Id).ToHashSet();
        var publicos = profissionais
            .Select(p => new ProfissionalPublico(p.Id, p.Nome, [.. p.Servicos.Select(s => s.ServicoId).Where(ativos.Contains).Order()]))
            .Where(p => p.ServicoIds.Count > 0)
            .ToList();
        var feitos = publicos.SelectMany(p => p.ServicoIds).ToHashSet();

        return new PaginaPublicaResponse(
            e.Nome, e.Slug, e.Telefone, e.Email, e.Endereco, primeiro, ultimo,
            e.AntecedenciaMinimaMinutos, e.ConfirmacaoAutomatica,
            [.. servicos.Where(s => feitos.Contains(s.Id)).Select(s => new ServicoPublico(s.Id, s.Nome, s.Descricao, s.DuracaoMinutos, s.Preco))],
            publicos);
    }

    /// <summary>Dias do período com pelo menos um horário livre (para o calendário desabilitar os outros).</summary>
    public async Task<DiasLivresResponse> DiasAsync(Guid servicoId, DateOnly de, DateOnly ate, Guid? profissionalId, CancellationToken ct)
    {
        if (ate < de || ate.DayNumber - de.DayNumber >= DiasMaximosNaConsulta)
            throw new ValidacaoException(new Dictionary<string, string[]>
            {
                ["ate"] = [$"Informe um período de 1 a {DiasMaximosNaConsulta} dias, com o fim depois do início."],
            });

        var (e, fuso, servico, candidatos) = await CarregarAsync(servicoId, profissionalId, ct);
        var (primeiro, ultimo) = Janela(e);
        if (de < primeiro) de = primeiro;
        if (ate > ultimo) ate = ultimo;
        if (ate < de || candidatos.Count == 0) return new DiasLivresResponse(servicoId, []);

        var periodo = new Intervalo(HoraLocal.Dia(de, fuso).Inicio, HoraLocal.Dia(ate, fuso).Fim + servico.TempoNaAgenda);
        var agendas = await leitor.AgendasAsync(candidatos, periodo, fuso, ignorar: null, ct);
        var regras = Regras(e);
        var duracao = TimeSpan.FromMinutes(servico.DuracaoMinutos);

        var dias = new List<DateOnly>();
        for (var dia = de; dia <= ate; dia = dia.AddDays(1))
            if (candidatos.Any(p => CalculadoraDisponibilidade.HorariosLivres(dia, duracao, servico.TempoNaAgenda, agendas[p.Id], regras).Count > 0))
                dias.Add(dia);
        return new DiasLivresResponse(servicoId, dias);
    }

    /// <summary>Horários livres no dia. Sem profissional, a junção de todos (quem atende é escolhido ao marcar).</summary>
    public async Task<HorariosPublicosResponse> HorariosAsync(Guid servicoId, DateOnly data, Guid? profissionalId, CancellationToken ct)
    {
        var (e, fuso, servico, candidatos) = await CarregarAsync(servicoId, profissionalId, ct);
        var dia = HoraLocal.Dia(data, fuso);
        var agendas = await leitor.AgendasAsync(candidatos, new Intervalo(dia.Inicio, dia.Fim + servico.TempoNaAgenda), fuso, ignorar: null, ct);
        var regras = Regras(e);
        var duracao = TimeSpan.FromMinutes(servico.DuracaoMinutos);

        var horarios = candidatos
            .SelectMany(p => CalculadoraDisponibilidade.HorariosLivres(data, duracao, servico.TempoNaAgenda, agendas[p.Id], regras))
            .Distinct().Order()
            .Select(i => HoraLocal.ParaLocal(i, fuso).ToString("HH:mm"));
        return new HorariosPublicosResponse(data, servicoId, [.. horarios]);
    }

    /// <summary>
    /// Marca com a trava dos candidatos e confere de novo dentro dela. O cliente é reconhecido pelo telefone;
    /// se já existe, nada do cadastro dele muda (um anônimo não altera dados de ninguém).
    /// </summary>
    public async Task<MarcacaoPublicaResponse> MarcarAsync(PedidoPublico pedido, CancellationToken ct)
    {
        var (e, fuso, servico, candidatos) = await CarregarAsync(pedido.ServicoId, pedido.ProfissionalId, ct);
        if (candidatos.Count == 0) throw new RegraDeNegocioException("Nenhum profissional atende este serviço no momento.");

        var inicio = HoraLocal.ParaUtc(pedido.Inicio, fuso);
        var dia = HoraLocal.Dia(DateOnly.FromDateTime(pedido.Inicio), fuso);
        var codigo = CodigoDoCliente.Gerar();

        var id = await trava.ExecutarAsync([.. candidatos.Select(p => p.Id)], async ct =>
        {
            var agendas = await leitor.AgendasAsync(candidatos, new Intervalo(dia.Inicio, dia.Fim + servico.TempoNaAgenda), fuso, ignorar: null, ct);
            var (escolhido, motivo) = CalculadoraDisponibilidade.EscolherProfissional(
                inicio, TimeSpan.FromMinutes(servico.DuracaoMinutos), servico.TempoNaAgenda,
                [.. candidatos.Select(p => (p.Id, agendas[p.Id]))], Regras(e));
            if (escolhido is not { } profissionalId)
                throw motivo!.Motivo is MotivoIndisponivel.Ocupado or MotivoIndisponivel.Bloqueado
                    ? new ConflitoException("Este horário acabou de ser ocupado. Escolha outro.")
                    : new RegraDeNegocioException(motivo.Mensagem);

            var agora = relogio.GetUtcNow();
            var telefone = Telefone.Normalizar(pedido.Telefone);
            var cliente = await db.Clientes.FirstOrDefaultAsync(c => c.Telefone == telefone, ct);
            if (cliente is null)
            {
                cliente = new Cliente(e.Id, pedido.Nome, pedido.Telefone, pedido.Email, agora);
                db.Clientes.Add(cliente);
            }

            var agendamento = new Agendamento(e.Id, cliente.Id, profissionalId, servico, inicio,
                OrigemAgendamento.PaginaPublica, jaConfirmado: e.ConfirmacaoAutomatica, pedido.Observacoes, agora);
            agendamento.DefinirCodigoDoCliente(codigo.Hash);
            db.Agendamentos.Add(agendamento);
            await db.SaveChangesAsync(ct);
            return agendamento.Id;
        }, ct);

        return new MarcacaoPublicaResponse(codigo.Texto, await RespostaAsync(a => a.Id == id, ct));
    }

    public async Task<AgendamentoPublicoResponse> ObterPorCodigoAsync(string codigo, CancellationToken ct)
    {
        var hash = HashOuNaoEncontrado(codigo);
        return await RespostaAsync(a => a.CodigoClienteHash == hash, ct);
    }

    /// <summary>Cancelamento pelo próprio cliente, até a antecedência mínima da empresa.</summary>
    public async Task<AgendamentoPublicoResponse> CancelarPorCodigoAsync(string codigo, CancellationToken ct)
    {
        var hash = HashOuNaoEncontrado(codigo);
        var e = await EmpresaAsync(ct);
        var agendamento = await db.Agendamentos.FirstOrDefaultAsync(a => a.CodigoClienteHash == hash, ct) ?? throw NaoEncontrado();
        agendamento.CancelarPeloCliente(TimeSpan.FromMinutes(e.AntecedenciaMinimaMinutos), relogio.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return await RespostaAsync(a => a.Id == agendamento.Id, ct);
    }

    // ---------------- apoio ----------------

    private async Task<Empresa> EmpresaAsync(CancellationToken ct)
    {
        var id = empresa.Obrigatoria();
        return await db.Empresas.AsNoTracking().SingleAsync(x => x.Id == id, ct);
    }

    private RegrasDeMarcacao Regras(Empresa e) =>
        RegrasDeMarcacao.PaginaPublica(relogio.GetUtcNow(), e.AntecedenciaMinimaMinutos, e.JanelaMaximaDias);

    /// <summary>Hoje e o último dia da janela, no fuso da empresa.</summary>
    private (DateOnly Primeiro, DateOnly Ultimo) Janela(Empresa e)
    {
        var fuso = HoraLocal.Fuso(e.FusoHorario);
        var agora = relogio.GetUtcNow();
        return (DateOnly.FromDateTime(HoraLocal.ParaLocal(agora, fuso)),
                DateOnly.FromDateTime(HoraLocal.ParaLocal(agora.AddDays(e.JanelaMaximaDias), fuso)));
    }

    /// <summary>Empresa, fuso, serviço (ativo) e quem pode atender: o profissional pedido ou todos os ativos que fazem o serviço.</summary>
    private async Task<(Empresa, TimeZoneInfo, Servico, List<Profissional>)> CarregarAsync(Guid servicoId, Guid? profissionalId, CancellationToken ct)
    {
        var e = await EmpresaAsync(ct);
        var servico = await db.Servicos.AsNoTracking().FirstOrDefaultAsync(s => s.Id == servicoId && s.Ativo, ct)
            ?? throw new NaoEncontradoException("Serviço não encontrado.");

        var consulta = db.Profissionais.AsNoTracking().Include(p => p.Horarios)
            .Where(p => p.Ativo && p.Servicos.Any(s => s.ServicoId == servicoId));
        if (profissionalId is { } id) consulta = consulta.Where(p => p.Id == id);
        var candidatos = await consulta.OrderBy(p => p.Nome).ThenBy(p => p.Id).ToListAsync(ct);
        if (profissionalId is not null && candidatos.Count == 0)
            throw new NaoEncontradoException("Profissional não encontrado para este serviço.");
        return (e, HoraLocal.Fuso(e.FusoHorario), servico, candidatos);
    }

    private async Task<AgendamentoPublicoResponse> RespostaAsync(System.Linq.Expressions.Expression<Func<Agendamento, bool>> filtro, CancellationToken ct)
    {
        var e = await EmpresaAsync(ct);
        var fuso = HoraLocal.Fuso(e.FusoHorario);
        var x = await (
            from a in db.Agendamentos.AsNoTracking().Where(filtro)
            join p in db.Profissionais on a.ProfissionalId equals p.Id
            join s in db.Servicos on a.ServicoId equals s.Id
            select new { Agendamento = a, ProfissionalNome = p.Nome, ServicoNome = s.Nome }).FirstOrDefaultAsync(ct)
            ?? throw NaoEncontrado();

        var ag = x.Agendamento;
        var antecedencia = TimeSpan.FromMinutes(e.AntecedenciaMinimaMinutos);
        return new AgendamentoPublicoResponse(
            ag.Status.ToString(), HoraLocal.ParaLocal(ag.Inicio, fuso), HoraLocal.ParaLocal(ag.Fim, fuso),
            x.ServicoNome, x.ProfissionalNome, ag.Preco,
            ag.PodeSerCanceladoPeloCliente(antecedencia, relogio.GetUtcNow()), HoraLocal.ParaLocal(ag.Inicio - antecedencia, fuso));
    }

    private static byte[] HashOuNaoEncontrado(string codigo) =>
        CodigoDoCliente.Valido(codigo) ? CodigoDoCliente.Hash(codigo) : throw NaoEncontrado();

    /// <summary>Mesma resposta para código errado e inexistente: não dá para "adivinhar" pela mensagem.</summary>
    private static NaoEncontradoException NaoEncontrado() => new("Agendamento não encontrado. Confira o link.");
}
