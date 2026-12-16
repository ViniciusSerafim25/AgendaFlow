using AgendaFlow.Domain.Agenda;
using AgendaFlow.Domain.Clientes;
using AgendaFlow.Domain.Empresas;
using AgendaFlow.Domain.Profissionais;
using AgendaFlow.Domain.Servicos;
using Microsoft.EntityFrameworkCore;

namespace AgendaFlow.Application.Abstracoes;

/// <summary>
/// Acesso aos dados para os casos de uso. Implementado pelo AppDbContext (Infrastructure).
/// Os conjuntos de dados de empresa já vêm filtrados pela empresa atual.
/// </summary>
public interface IAppDbContext
{
    DbSet<Empresa> Empresas { get; }
    DbSet<Cliente> Clientes { get; }
    DbSet<Servico> Servicos { get; }
    DbSet<Profissional> Profissionais { get; }
    DbSet<Bloqueio> Bloqueios { get; }
    DbSet<Agendamento> Agendamentos { get; }

    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
