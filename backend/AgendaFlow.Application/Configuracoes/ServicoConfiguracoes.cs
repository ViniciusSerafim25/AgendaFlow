using AgendaFlow.Application.Abstracoes;
using AgendaFlow.Application.Comum;
using AgendaFlow.Domain.Empresas;
using Microsoft.EntityFrameworkCore;

namespace AgendaFlow.Application.Configuracoes;

/// <summary>Dados da empresa e preferências do agendamento online. Só o dono (a rota exige).</summary>
public sealed class ServicoConfiguracoes(IAppDbContext db, IEmpresaAtual empresa)
{
    public async Task<ConfiguracoesResponse> ObterAsync(CancellationToken ct)
    {
        var id = empresa.Obrigatoria();
        return Resposta(await db.Empresas.AsNoTracking().SingleAsync(e => e.Id == id, ct));
    }

    public async Task<ConfiguracoesResponse> AtualizarAsync(ConfiguracoesRequest pedido, CancellationToken ct)
    {
        var id = empresa.Obrigatoria();
        var e = await db.Empresas.SingleAsync(x => x.Id == id, ct);
        if (!e.Versao.AsSpan().SequenceEqual(pedido.Versao))
            throw new ConflitoException("As configurações foram alteradas em outra tela. Recarregue e confira antes de salvar.");

        e.Renomear(pedido.Nome);
        e.DefinirContato(pedido.Telefone, pedido.Email, pedido.Endereco);
        e.DefinirJanelaPublica(pedido.AntecedenciaMinimaMinutos, pedido.JanelaMaximaDias);
        e.ConfirmacaoAutomatica = pedido.ConfirmacaoAutomatica;
        await db.SaveChangesAsync(ct); // rowversion: gravação no meio do caminho também vira 409
        return Resposta(e);
    }

    private static ConfiguracoesResponse Resposta(Empresa e) =>
        new(e.Nome, e.Slug, e.FusoHorario, e.Telefone, e.Email, e.Endereco,
            e.ConfirmacaoAutomatica, e.AntecedenciaMinimaMinutos, e.JanelaMaximaDias, e.Versao);
}
