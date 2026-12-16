namespace AgendaFlow.Application.Abstracoes;

/// <summary>
/// A empresa do usuário logado (vem do token). Null fora de uma sessão: página pública, cadastro, tarefas.
/// Todas as consultas a dados de empresa são filtradas por ela.
/// </summary>
public interface IEmpresaAtual
{
    Guid? EmpresaId { get; }
}
