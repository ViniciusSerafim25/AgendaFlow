using AgendaFlow.Application.Abstracoes;
using AgendaFlow.Application.Comum;
using AgendaFlow.Domain.Agenda;
using AgendaFlow.Domain.Comum;
using Microsoft.EntityFrameworkCore;

namespace AgendaFlow.Application.Agenda;

/// <summary>Horários livres de um serviço num dia, por profissional. Mesma regra que a marcação usa.</summary>
public sealed class ServicoDisponibilidade(IAppDbContext db, IEmpresaAtual empresa, TimeProvider relogio)
{
    private readonly LeitorDeAgenda leitor = new(db, empresa);

    public async Task<DisponibilidadeResponse> ConsultarAsync(Guid servicoId, DateOnly data, Guid? profissionalId, CancellationToken ct)
    {
        var servico = await db.Servicos.AsNoTracking().FirstOrDefaultAsync(s => s.Id == servicoId, ct)
            ?? throw new NaoEncontradoException("Serviço não encontrado.");
        if (!servico.Ativo) throw new RegraDeNegocioException("Este serviço está desativado.");

        var consulta = db.Profissionais.AsNoTracking().Include(p => p.Horarios)
            .Where(p => p.Ativo && p.Servicos.Any(s => s.ServicoId == servicoId));
        if (profissionalId is { } id) consulta = consulta.Where(p => p.Id == id);
        var profissionais = await consulta.OrderBy(p => p.Nome).ToListAsync(ct);

        var fuso = await leitor.FusoAsync(ct);
        var dia = HoraLocal.Dia(data, fuso);
        var periodo = new Intervalo(dia.Inicio, dia.Fim + servico.TempoNaAgenda);
        var agendas = await leitor.AgendasAsync(profissionais, periodo, fuso, ignorar: null, ct);
        var regras = RegrasDeMarcacao.Painel(relogio.GetUtcNow());
        var duracao = TimeSpan.FromMinutes(servico.DuracaoMinutos);

        var porProfissional = profissionais.Select(p => new HorariosDoProfissional(p.Id, p.Nome,
            [.. CalculadoraDisponibilidade.HorariosLivres(data, duracao, servico.TempoNaAgenda, agendas[p.Id], regras)
                .Select(i => HoraLocal.ParaLocal(i, fuso).ToString("HH:mm"))]));
        return new DisponibilidadeResponse(data, servicoId, servico.DuracaoMinutos, [.. porProfissional]);
    }
}
