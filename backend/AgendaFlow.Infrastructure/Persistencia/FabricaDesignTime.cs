using AgendaFlow.Application.Abstracoes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace AgendaFlow.Infrastructure.Persistencia;

/// <summary>
/// Usada só pelo `dotnet ef` (gerar migrations). Não abre conexão: a string abaixo é o banco local de desenvolvimento.
/// Pode ser trocada pela variável AGENDAFLOW_CONNECTION.
/// </summary>
internal sealed class FabricaDesignTime : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var conexao = Environment.GetEnvironmentVariable("AGENDAFLOW_CONNECTION")
            ?? "Server=127.0.0.1,14333;Database=AgendaFlow;User Id=sa;Password=AgendaFlow#Dev2026;TrustServerCertificate=True";
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(conexao).Options;
        return new AppDbContext(options, new SemEmpresa());
    }

    private sealed class SemEmpresa : IEmpresaAtual
    {
        public Guid? EmpresaId => null;
    }
}
