using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AgendaFlow.Infrastructure.Persistencia;

/// <summary>
/// Aplica as migrations pendentes. Ligado em desenvolvimento e nos testes (Banco:AplicarMigrationsAoIniciar);
/// em produção as migrations rodam no pipeline de deploy, antes da nova versão subir.
/// </summary>
public sealed class InicializadorBanco(AppDbContext db, ILogger<InicializadorBanco> log)
{
    public async Task AplicarMigrationsAsync(CancellationToken ct = default)
    {
        var pendentes = (await db.Database.GetPendingMigrationsAsync(ct)).ToList();
        if (pendentes.Count == 0) return;
        log.LogInformation("Aplicando {Quantidade} migration(s): {Nomes}", pendentes.Count, string.Join(", ", pendentes));
        await db.Database.MigrateAsync(ct);
    }
}
