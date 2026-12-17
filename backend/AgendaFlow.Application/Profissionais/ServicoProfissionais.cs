using AgendaFlow.Application.Abstracoes;
using AgendaFlow.Application.Comum;
using AgendaFlow.Domain.Profissionais;
using Microsoft.EntityFrameworkCore;

namespace AgendaFlow.Application.Profissionais;

/// <summary>Quem atende: dados, serviços que faz e grade semanal. Não é apagado, só desativado.</summary>
public sealed class ServicoProfissionais(IAppDbContext db, IEmpresaAtual empresa)
{
    /// <summary>Com serviços e grade: a agenda usa a grade de todos para sombrear o que é fora do expediente.</summary>
    public async Task<IReadOnlyList<ProfissionalDetalhe>> ListarAsync(bool? ativos, CancellationToken ct)
    {
        IQueryable<Profissional> consulta = db.Profissionais.AsNoTracking().Include(p => p.Servicos).Include(p => p.Horarios);
        if (ativos is { } a) consulta = consulta.Where(p => p.Ativo == a);
        var lista = await consulta.OrderBy(p => p.Nome).ThenBy(p => p.Id).ToListAsync(ct);
        return [.. lista.Select(Detalhe)];
    }

    public async Task<ProfissionalDetalhe> ObterAsync(Guid id, CancellationToken ct) =>
        Detalhe(await db.Profissionais.AsNoTracking()
            .Include(p => p.Servicos).Include(p => p.Horarios)
            .FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw NaoEncontrado());

    public async Task<ProfissionalDetalhe> CriarAsync(ProfissionalRequest pedido, CancellationToken ct)
    {
        var profissional = new Profissional(empresa.Obrigatoria(), pedido.Nome);
        profissional.Atualizar(pedido.Nome, pedido.Email, pedido.Telefone);
        db.Profissionais.Add(profissional);
        await db.SaveChangesAsync(ct);
        return Detalhe(profissional);
    }

    public async Task<ProfissionalDetalhe> AtualizarAsync(Guid id, ProfissionalRequest pedido, CancellationToken ct)
    {
        var profissional = await CarregarCompleto(id, ct);
        profissional.Atualizar(pedido.Nome, pedido.Email, pedido.Telefone);
        await db.SaveChangesAsync(ct);
        return Detalhe(profissional);
    }

    /// <summary>Troca a lista inteira. Cada serviço precisa existir nesta empresa (ativo ou não).</summary>
    public async Task<ProfissionalDetalhe> DefinirServicosAsync(Guid id, ServicosDoProfissionalRequest pedido, CancellationToken ct)
    {
        var profissional = await CarregarCompleto(id, ct);
        var pedidos = pedido.ServicoIds.Distinct().ToList();
        var existentes = await db.Servicos.Where(s => pedidos.Contains(s.Id)).Select(s => s.Id).ToListAsync(ct);
        var faltando = pedidos.Except(existentes).ToList();
        if (faltando.Count > 0)
            throw new ValidacaoException(new Dictionary<string, string[]>
            {
                ["servicoIds"] = [$"Serviço não encontrado: {string.Join(", ", faltando)}."],
            });

        profissional.DefinirServicos(pedidos);
        await db.SaveChangesAsync(ct);
        return Detalhe(profissional);
    }

    public async Task<ProfissionalDetalhe> DefinirHorariosAsync(Guid id, HorariosDoProfissionalRequest pedido, CancellationToken ct)
    {
        var profissional = await CarregarCompleto(id, ct);
        profissional.DefinirHorarios(pedido.Faixas.Select(f => (f.DiaSemana, f.Inicio, f.Fim)));
        await db.SaveChangesAsync(ct);
        return Detalhe(profissional);
    }

    public async Task DefinirAtivoAsync(Guid id, bool ativo, CancellationToken ct)
    {
        var profissional = await db.Profissionais.FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw NaoEncontrado();
        if (ativo) profissional.Ativar(); else profissional.Desativar();
        await db.SaveChangesAsync(ct);
    }

    private async Task<Profissional> CarregarCompleto(Guid id, CancellationToken ct) =>
        await db.Profissionais.Include(p => p.Servicos).Include(p => p.Horarios)
            .FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw NaoEncontrado();

    private static ProfissionalDetalhe Detalhe(Profissional p) => new(
        p.Id, p.Nome, p.Email, p.Telefone, p.Ativo,
        p.Servicos.Select(s => s.ServicoId).Order().ToList(),
        p.Horarios.OrderBy(h => h.DiaSemana).ThenBy(h => h.Inicio)
            .Select(h => new FaixaHorario(h.DiaSemana, h.Inicio, h.Fim)).ToList());

    private static NaoEncontradoException NaoEncontrado() => new("Profissional não encontrado.");
}
