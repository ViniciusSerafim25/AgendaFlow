using AgendaFlow.Domain.Empresas;
using AgendaFlow.Infrastructure.Identidade;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgendaFlow.Infrastructure.Persistencia.Configuracoes;

/// <summary>Tabelas do Identity com nomes em português e o vínculo do usuário com a empresa.</summary>
internal sealed class UsuarioConfig : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> b)
    {
        b.ToTable("Usuarios");
        b.Property(x => x.Nome).HasMaxLength(Usuario.NomeMaximo).IsRequired();
        b.Property(x => x.Papel).HasConversion<byte>();
        b.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.EmpresaId);
        // O Identity cria este índice sem unicidade; o login é por e-mail, então o banco também garante que é único.
        b.HasIndex(x => x.NormalizedEmail).HasDatabaseName("EmailIndex")
            .IsUnique().HasFilter("[NormalizedEmail] IS NOT NULL");
    }
}

internal sealed class UsuarioClaimConfig : IEntityTypeConfiguration<IdentityUserClaim<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserClaim<Guid>> b) => b.ToTable("UsuarioClaims");
}

internal sealed class UsuarioLoginConfig : IEntityTypeConfiguration<IdentityUserLogin<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserLogin<Guid>> b) => b.ToTable("UsuarioLogins");
}

internal sealed class UsuarioTokenConfig : IEntityTypeConfiguration<IdentityUserToken<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserToken<Guid>> b) => b.ToTable("UsuarioTokens");
}
