namespace AgendaFlow.Application.Abstracoes;

/// <summary>
/// Executa uma alteração de agenda com exclusividade sobre os profissionais envolvidos: pedidos para o mesmo
/// profissional esperam a vez; para profissionais diferentes, seguem em paralelo. Dentro da ação, confira o
/// horário de novo e grave (SaveChanges); a confirmação da transação fica com a trava.
/// Implementada na Infrastructure (transação + sp_getapplock do SQL Server).
/// </summary>
public interface ITravaDeAgenda
{
    Task<T> ExecutarAsync<T>(IReadOnlyCollection<Guid> profissionalIds, Func<CancellationToken, Task<T>> acao, CancellationToken ct);
}
