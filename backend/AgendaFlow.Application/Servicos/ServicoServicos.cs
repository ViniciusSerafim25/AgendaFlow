using AgendaFlow.Application.Abstracoes;
using AgendaFlow.Application.Comum;
using AgendaFlow.Domain.Servicos;
using Microsoft.EntityFrameworkCore;

namespace AgendaFlow.Application.Servicos;

/// <summary>Catálogo de serviços da empresa. Serviço não é apagado, só desativado (o histórico aponta para ele).</summary>
public sealed class ServicoServicos(IAppDbContext db, IEmpresaAtual empresa)
{
    public async Task<IReadOnlyList<ServicoResponse>> ListarAsync(bool? ativos, CancellationToken ct)
    {
        var consulta = db.Servicos.AsNoTracking();
        if (ativos is { } a) consulta = consulta.Where(s => s.Ativo == a);
        return await consulta.OrderBy(s => s.Nome).ThenBy(s => s.Id)
            .Select(s => new ServicoResponse(s.Id, s.Nome, s.Descricao, s.DuracaoMinutos, s.IntervaloAposMinutos, s.Preco, s.Ativo))
            .ToListAsync(ct);
    }

    public async Task<ServicoResponse> ObterAsync(Guid id, CancellationToken ct) =>
        Resposta(await db.Servicos.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct) ?? throw NaoEncontrado());

    public async Task<ServicoResponse> CriarAsync(ServicoRequest pedido, CancellationToken ct)
    {
        var servico = new Servico(empresa.Obrigatoria(), pedido.Nome, pedido.DuracaoMinutos, pedido.Preco);
        servico.Atualizar(pedido.Nome, pedido.Descricao, pedido.DuracaoMinutos, pedido.IntervaloAposMinutos, pedido.Preco);
        db.Servicos.Add(servico);
        await db.SaveChangesAsync(ct);
        return Resposta(servico);
    }

    /// <summary>Agendamentos já marcados guardam preço e duração próprios: editar aqui não mexe neles.</summary>
    public async Task<ServicoResponse> AtualizarAsync(Guid id, ServicoRequest pedido, CancellationToken ct)
    {
        var servico = await Carregar(id, ct);
        servico.Atualizar(pedido.Nome, pedido.Descricao, pedido.DuracaoMinutos, pedido.IntervaloAposMinutos, pedido.Preco);
        await db.SaveChangesAsync(ct);
        return Resposta(servico);
    }

    public async Task DefinirAtivoAsync(Guid id, bool ativo, CancellationToken ct)
    {
        var servico = await Carregar(id, ct);
        if (ativo) servico.Ativar(); else servico.Desativar();
        await db.SaveChangesAsync(ct);
    }

    private async Task<Servico> Carregar(Guid id, CancellationToken ct) =>
        await db.Servicos.FirstOrDefaultAsync(s => s.Id == id, ct) ?? throw NaoEncontrado();

    private static ServicoResponse Resposta(Servico s) =>
        new(s.Id, s.Nome, s.Descricao, s.DuracaoMinutos, s.IntervaloAposMinutos, s.Preco, s.Ativo);

    private static NaoEncontradoException NaoEncontrado() => new("Serviço não encontrado.");
}
