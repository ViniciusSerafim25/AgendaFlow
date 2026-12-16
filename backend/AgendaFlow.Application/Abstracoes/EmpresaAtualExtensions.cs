namespace AgendaFlow.Application.Abstracoes;

public static class EmpresaAtualExtensions
{
    /// <summary>A empresa do usuário logado. Rotas do painel sempre têm uma (a política padrão exige login).</summary>
    public static Guid Obrigatoria(this IEmpresaAtual empresa) =>
        empresa.EmpresaId ?? throw new InvalidOperationException("Operação do painel sem empresa na sessão.");
}
