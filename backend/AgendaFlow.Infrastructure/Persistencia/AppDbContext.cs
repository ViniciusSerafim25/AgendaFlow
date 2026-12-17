using System.Linq.Expressions;
using AgendaFlow.Application.Abstracoes;
using AgendaFlow.Domain.Agenda;
using AgendaFlow.Domain.Clientes;
using AgendaFlow.Domain.Comum;
using AgendaFlow.Domain.Empresas;
using AgendaFlow.Domain.Profissionais;
using AgendaFlow.Domain.Servicos;
using AgendaFlow.Infrastructure.Identidade;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace AgendaFlow.Infrastructure.Persistencia;

/// <summary>
/// Banco da aplicação. Isolamento entre empresas em duas frentes:
/// 1. Leitura: todo dado de empresa (<see cref="IPertenceAEmpresa"/>) é filtrado pela empresa atual.
///    Sem empresa atual (ex.: página pública) a consulta não devolve nada, a menos que o caso de uso
///    use IgnoreQueryFilters() e filtre a empresa explicitamente.
/// 2. Gravação: com uma empresa atual, gravar ou apagar dado de outra empresa é recusado.
/// No banco, as chaves estrangeiras compostas (EmpresaId, Id) impedem misturar empresas
/// (ex.: agendamento de uma empresa com profissional de outra).
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options, IEmpresaAtual empresaAtual)
    : IdentityUserContext<Usuario, Guid>(options), IAppDbContext, IDataProtectionKeyContext
{
    public DbSet<Empresa> Empresas => Set<Empresa>();
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Servico> Servicos => Set<Servico>();
    public DbSet<Profissional> Profissionais => Set<Profissional>();
    public DbSet<Bloqueio> Bloqueios => Set<Bloqueio>();
    public DbSet<Agendamento> Agendamentos => Set<Agendamento>();

    /// <summary>Sessões (só a Infrastructure usa; fora do IAppDbContext).</summary>
    public DbSet<TokenRenovacao> TokensRenovacao => Set<TokenRenovacao>();

    /// <summary>
    /// Chaves do Data Protection (assinam os links de convite e de redefinir senha). No banco, e não no disco do
    /// container: sobrevivem a reinícios e valem para mais de uma instância da API.
    /// </summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    /// <summary>Lida a cada consulta (o filtro referencia esta propriedade, não um valor fixo).</summary>
    public Guid? EmpresaIdAtual => empresaAtual.EmpresaId;

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        foreach (var tipo in builder.Model.GetEntityTypes()
                     .Where(t => typeof(IPertenceAEmpresa).IsAssignableFrom(t.ClrType)))
        {
            // e => (Guid?)e.EmpresaId == this.EmpresaIdAtual
            var e = Expression.Parameter(tipo.ClrType, "e");
            var filtro = Expression.Lambda(
                Expression.Equal(
                    Expression.Convert(Expression.Property(e, nameof(IPertenceAEmpresa.EmpresaId)), typeof(Guid?)),
                    Expression.Property(Expression.Constant(this), nameof(EmpresaIdAtual))),
                e);
            builder.Entity(tipo.ClrType).HasQueryFilter(filtro);
        }
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ConferirEmpresa();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default)
    {
        ConferirEmpresa();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, ct);
    }

    private void ConferirEmpresa()
    {
        if (EmpresaIdAtual is not { } atual) return;

        var invasor = ChangeTracker.Entries<IPertenceAEmpresa>()
            .FirstOrDefault(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
                                 && x.Entity.EmpresaId != atual);
        if (invasor is not null)
            throw new InvalidOperationException(
                $"Gravação recusada: {invasor.Metadata.ClrType.Name} pertence a outra empresa.");
    }
}
