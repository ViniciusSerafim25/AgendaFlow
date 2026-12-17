using AgendaFlow.Domain.Empresas;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgendaFlow.Infrastructure.Persistencia.Configuracoes;

internal sealed class EmpresaConfig : IEntityTypeConfiguration<Empresa>
{
    public void Configure(EntityTypeBuilder<Empresa> b)
    {
        b.ToTable("Empresas");
        b.HasKey(x => x.Id);
        b.Property(x => x.Nome).HasMaxLength(Empresa.NomeMaximo).IsRequired();
        b.Property(x => x.Slug).HasMaxLength(Slug.TamanhoMaximo).IsUnicode(false).IsRequired();
        b.HasIndex(x => x.Slug).IsUnique();
        b.Property(x => x.FusoHorario).HasMaxLength(64).IsUnicode(false).IsRequired();
        b.Property(x => x.Telefone).HasMaxLength(Empresa.TelefoneMaximo).IsUnicode(false);
        b.Property(x => x.Email).HasMaxLength(Empresa.EmailMaximo);
        b.Property(x => x.Endereco).HasMaxLength(Empresa.EnderecoMaximo);
        b.Property(x => x.Versao).IsRowVersion();
    }
}
