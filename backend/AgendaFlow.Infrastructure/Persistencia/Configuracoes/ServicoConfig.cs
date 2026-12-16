using AgendaFlow.Domain.Servicos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgendaFlow.Infrastructure.Persistencia.Configuracoes;

internal sealed class ServicoConfig : IEntityTypeConfiguration<Servico>
{
    public void Configure(EntityTypeBuilder<Servico> b)
    {
        b.ToTable("Servicos");
        b.HasKey(x => x.Id);
        b.PertenceAEmpresa(chaveComposta: true);

        b.Property(x => x.Nome).HasMaxLength(Servico.NomeMaximo).IsRequired();
        b.Property(x => x.Descricao).HasMaxLength(Servico.DescricaoMaximo);
        b.Property(x => x.Preco).HasPrecision(10, 2);
        b.HasIndex(x => new { x.EmpresaId, x.Nome });
    }
}
