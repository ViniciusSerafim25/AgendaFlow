using AgendaFlow.Domain.Clientes;
using AgendaFlow.Domain.Comum;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgendaFlow.Infrastructure.Persistencia.Configuracoes;

internal sealed class ClienteConfig : IEntityTypeConfiguration<Cliente>
{
    public void Configure(EntityTypeBuilder<Cliente> b)
    {
        b.ToTable("Clientes");
        b.HasKey(x => x.Id);
        b.PertenceAEmpresa(chaveComposta: true);

        b.Property(x => x.Nome).HasMaxLength(Cliente.NomeMaximo).IsRequired();
        b.Property(x => x.Telefone).HasMaxLength(Telefone.DigitosMaximos).IsUnicode(false).IsRequired();
        b.Property(x => x.Email).HasMaxLength(256);
        b.Property(x => x.Observacoes).HasMaxLength(Cliente.ObservacoesMaximo);

        // Um cliente por telefone em cada empresa (reconhece quem volta pela página pública).
        b.HasIndex(x => new { x.EmpresaId, x.Telefone }).IsUnique();
        // Busca e listagem por nome.
        b.HasIndex(x => new { x.EmpresaId, x.Nome });
    }
}
