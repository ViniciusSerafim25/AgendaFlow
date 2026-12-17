using AgendaFlow.Application.Abstracoes;
using AgendaFlow.Application.Comum;
using AgendaFlow.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace AgendaFlow.Infrastructure.Agenda;

/// <summary>
/// Trava da agenda com sp_getapplock (decisão 6 em docs/architecture/decisoes.md).
///
/// Uma trava exclusiva por profissional, presa à transação: pedidos para o mesmo profissional entram em fila,
/// e a conferência de conflito dentro da ação enxerga tudo que os anteriores gravaram. Com dois profissionais
/// (remarcação), as travas são pegas sempre na mesma ordem, para dois pedidos cruzados não se esperarem para sempre.
/// </summary>
internal sealed class TravaDeAgenda(AppDbContext db) : ITravaDeAgenda
{
    /// <summary>Quanto um pedido espera na fila antes de desistir.</summary>
    private const int EsperaMaximaMs = 15_000;

    public Task<T> ExecutarAsync<T>(IReadOnlyCollection<Guid> profissionalIds, Func<CancellationToken, Task<T>> acao, CancellationToken ct)
    {
        var ordenados = profissionalIds.Distinct().Order().ToList();

        // Com EnableRetryOnFailure, transações do usuário precisam rodar dentro da estratégia de execução:
        // numa falha transitória, a tentativa inteira (travas + ação) recomeça do zero.
        return db.Database.CreateExecutionStrategy().ExecuteAsync(async ct =>
        {
            db.ChangeTracker.Clear(); // nada de uma tentativa anterior vaza para a próxima
            await using var transacao = await db.Database.BeginTransactionAsync(ct);
            foreach (var id in ordenados)
                await TravarAsync(id, ct);
            var resultado = await acao(ct);
            await transacao.CommitAsync(ct);
            return resultado;
        }, ct);
    }

    private async Task TravarAsync(Guid profissionalId, CancellationToken ct)
    {
        var recurso = $"agenda:{profissionalId:N}";
        var resultado = (await db.Database.SqlQuery<int>($"""
            DECLARE @r int;
            EXEC @r = sp_getapplock @Resource = {recurso}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = {EsperaMaximaMs};
            SELECT @r AS Value;
            """).ToListAsync(ct)).Single();

        // 0/1 = trava obtida; negativo = tempo esgotado, deadlock ou erro.
        if (resultado < 0)
            throw new ConflitoException("A agenda deste profissional está sendo alterada agora. Tente de novo em instantes.");
    }
}
