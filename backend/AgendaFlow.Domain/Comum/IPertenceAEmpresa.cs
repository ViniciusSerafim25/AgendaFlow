namespace AgendaFlow.Domain.Comum;

/// <summary>
/// Dado de uma empresa (tenant). Toda consulta é filtrada pela empresa do usuário logado
/// e nenhuma gravação aceita dados de outra empresa (ver AppDbContext na Infrastructure).
/// </summary>
public interface IPertenceAEmpresa
{
    Guid EmpresaId { get; }
}
