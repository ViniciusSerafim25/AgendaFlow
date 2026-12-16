using AgendaFlow.Infrastructure.Identidade;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgendaFlow.Infrastructure.Persistencia.Configuracoes;

internal sealed class TokenRenovacaoConfig : IEntityTypeConfiguration<TokenRenovacao>
{
    public void Configure(EntityTypeBuilder<TokenRenovacao> b)
    {
        b.ToTable("TokensRenovacao");
        b.HasKey(x => x.Id);
        b.Property(x => x.Hash).HasMaxLength(32).IsFixedLength();
        b.HasIndex(x => x.Hash).IsUnique();
        // Revogar a família toda (reuso) e todas as sessões de um usuário (troca de senha).
        b.HasIndex(x => x.Familia);
        b.HasIndex(x => x.UsuarioId);
        b.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Cascade);
    }
}
