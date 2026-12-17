using AgendaFlow.Domain.Agenda;
using AgendaFlow.Domain.Clientes;
using AgendaFlow.Domain.Profissionais;
using AgendaFlow.Domain.Servicos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgendaFlow.Infrastructure.Persistencia.Configuracoes;

internal sealed class BloqueioConfig : IEntityTypeConfiguration<Bloqueio>
{
    public void Configure(EntityTypeBuilder<Bloqueio> b)
    {
        b.ToTable("Bloqueios", t => t.HasCheckConstraint("CK_Bloqueios_Periodo", "[Fim] > [Inicio]"));
        b.HasKey(x => x.Id);
        b.PertenceAEmpresa();
        b.Ignore(x => x.Periodo);

        b.Property(x => x.Motivo).HasMaxLength(Bloqueio.MotivoMaximo);
        // Sem profissional = empresa toda; com profissional, ele precisa ser da mesma empresa.
        b.HasOne<Profissional>().WithMany()
            .HasForeignKey(x => new { x.EmpresaId, x.ProfissionalId })
            .HasPrincipalKey(x => new { x.EmpresaId, x.Id })
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.EmpresaId, x.Inicio });
    }
}

internal sealed class AgendamentoConfig : IEntityTypeConfiguration<Agendamento>
{
    public void Configure(EntityTypeBuilder<Agendamento> b)
    {
        b.ToTable("Agendamentos", t =>
        {
            t.HasCheckConstraint("CK_Agendamentos_Periodo", "[Fim] > [Inicio] AND [OcupadoAte] >= [Fim]");
            t.HasCheckConstraint("CK_Agendamentos_Preco", "[Preco] >= 0");
        });
        b.HasKey(x => x.Id);
        b.PertenceAEmpresa();
        b.Ignore(x => x.Ocupacao);
        b.Ignore(x => x.OcupaAgenda);

        b.Property(x => x.Preco).HasPrecision(10, 2);
        b.Property(x => x.Status).HasConversion<byte>();
        b.Property(x => x.Origem).HasConversion<byte>();
        b.Property(x => x.Observacoes).HasMaxLength(Agendamento.ObservacoesMaximo);
        b.Property(x => x.MotivoCancelamento).HasMaxLength(Agendamento.MotivoMaximo);
        b.Property(x => x.Versao).IsRowVersion();
        b.Property(x => x.CodigoClienteHash).HasMaxLength(32);

        // Cliente, profissional e serviço obrigatoriamente da mesma empresa do agendamento.
        // Sem cascata: o histórico não some quando um cadastro é removido.
        b.HasOne<Cliente>().WithMany()
            .HasForeignKey(x => new { x.EmpresaId, x.ClienteId })
            .HasPrincipalKey(x => new { x.EmpresaId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Profissional>().WithMany()
            .HasForeignKey(x => new { x.EmpresaId, x.ProfissionalId })
            .HasPrincipalKey(x => new { x.EmpresaId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Servico>().WithMany()
            .HasForeignKey(x => new { x.EmpresaId, x.ServicoId })
            .HasPrincipalKey(x => new { x.EmpresaId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);

        // Conferência de conflito: agendamentos que ocupam a agenda de um profissional num período.
        // Filtrado: cancelados (Status = 3) não ocupam horário e ficam fora do índice.
        b.HasIndex(x => new { x.EmpresaId, x.ProfissionalId, x.Inicio })
            .IncludeProperties(x => new { x.OcupadoAte, x.Status })
            .HasFilter("[Status] <> 3")
            .HasDatabaseName("IX_Agendamentos_Ocupacao");
        // Calendário da empresa e histórico do cliente.
        b.HasIndex(x => new { x.EmpresaId, x.Inicio });
        b.HasIndex(x => new { x.EmpresaId, x.ClienteId, x.Inicio });
        // Link do cliente (página pública): busca pelo hash do código; só agendamentos marcados por lá têm.
        b.HasIndex(x => new { x.EmpresaId, x.CodigoClienteHash }).IsUnique().HasFilter("[CodigoClienteHash] IS NOT NULL");
    }
}
