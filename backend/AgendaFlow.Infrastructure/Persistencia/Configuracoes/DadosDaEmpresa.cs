using AgendaFlow.Domain.Comum;
using AgendaFlow.Domain.Empresas;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgendaFlow.Infrastructure.Persistencia.Configuracoes;

/// <summary>Mapeamento comum a todo dado que pertence a uma empresa.</summary>
internal static class DadosDaEmpresa
{
    /// <summary>
    /// Chave estrangeira para a empresa (sem cascata: empresa não é apagada com dados dentro)
    /// e, opcionalmente, a chave alternativa (EmpresaId, Id) que as tabelas filhas usam nas FKs compostas.
    /// </summary>
    public static void PertenceAEmpresa<T>(this EntityTypeBuilder<T> b, bool chaveComposta = false)
        where T : class, IPertenceAEmpresa
    {
        b.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        if (chaveComposta)
            b.HasAlternateKey("EmpresaId", "Id");
    }
}
