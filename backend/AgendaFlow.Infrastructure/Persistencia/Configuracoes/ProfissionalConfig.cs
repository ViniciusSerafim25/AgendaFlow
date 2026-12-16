using AgendaFlow.Domain.Profissionais;
using AgendaFlow.Domain.Servicos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgendaFlow.Infrastructure.Persistencia.Configuracoes;

internal sealed class ProfissionalConfig : IEntityTypeConfiguration<Profissional>
{
    public void Configure(EntityTypeBuilder<Profissional> b)
    {
        b.ToTable("Profissionais");
        b.HasKey(x => x.Id);
        b.PertenceAEmpresa(chaveComposta: true);

        b.Property(x => x.Nome).HasMaxLength(Profissional.NomeMaximo).IsRequired();
        b.Property(x => x.Email).HasMaxLength(256);
        b.Property(x => x.Telefone).HasMaxLength(20).IsUnicode(false);
        b.HasIndex(x => new { x.EmpresaId, x.Nome });

        // Serviços que faz e grade semanal: apagados junto com o profissional.
        b.HasMany(x => x.Servicos).WithOne()
            .HasForeignKey(x => new { x.EmpresaId, x.ProfissionalId })
            .HasPrincipalKey(x => new { x.EmpresaId, x.Id })
            .OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Horarios).WithOne()
            .HasForeignKey(x => new { x.EmpresaId, x.ProfissionalId })
            .HasPrincipalKey(x => new { x.EmpresaId, x.Id })
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ProfissionalServicoConfig : IEntityTypeConfiguration<ProfissionalServico>
{
    public void Configure(EntityTypeBuilder<ProfissionalServico> b)
    {
        b.ToTable("ProfissionalServicos");
        b.HasKey(x => new { x.EmpresaId, x.ProfissionalId, x.ServicoId });
        b.HasOne<Servico>().WithMany()
            .HasForeignKey(x => new { x.EmpresaId, x.ServicoId })
            .HasPrincipalKey(x => new { x.EmpresaId, x.Id })
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class HorarioTrabalhoConfig : IEntityTypeConfiguration<HorarioTrabalho>
{
    public void Configure(EntityTypeBuilder<HorarioTrabalho> b)
    {
        b.ToTable("HorariosTrabalho");
        b.HasKey(x => x.Id);
        b.Property(x => x.DiaSemana).HasConversion<byte>();
        b.HasIndex(x => new { x.EmpresaId, x.ProfissionalId, x.DiaSemana });
    }
}
