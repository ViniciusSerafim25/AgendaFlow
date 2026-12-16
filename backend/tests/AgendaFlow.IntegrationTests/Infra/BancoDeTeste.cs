using AgendaFlow.Application.Abstracoes;
using AgendaFlow.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(AgendaFlow.IntegrationTests.Infra.BancoDeTeste))]

namespace AgendaFlow.IntegrationTests.Infra;

/// <summary>
/// Um SQL Server em container para todos os testes (sobe uma vez, ~15 s) com a API apontando para ele.
/// Cada teste cria as próprias empresas, então os testes não interferem uns nos outros.
/// </summary>
public sealed class BancoDeTeste : IAsyncLifetime
{
    private readonly MsSqlContainer _container =
        new MsSqlBuilder("mcr.microsoft.com/mssql/server:2025-latest").Build();

    private ApiDeTeste? _api;

    public string Conexao { get; private set; } = "";
    public ApiDeTeste Api => _api ?? throw new InvalidOperationException("O banco de teste não subiu.");

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();
        Conexao = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(_container.GetConnectionString())
            { InitialCatalog = "AgendaFlow" }.ConnectionString;

        // A API aplica as migrations ao subir (Banco:AplicarMigrationsAoIniciar).
        _api = new ApiDeTeste(Conexao);
        _ = _api.Server;
    }

    public async ValueTask DisposeAsync()
    {
        // Se a subida falhou no meio, limpa só o que chegou a existir (sem esconder o erro original).
        if (_api is not null) await _api.DisposeAsync();
        await _container.DisposeAsync();
    }

    /// <summary>Um "navegador" novo (cookies próprios) falando com a API.</summary>
    public Sessao NovaSessao(ApiDeTeste? api = null) => new((api ?? Api).CreateClient());

    /// <summary>Contexto do banco "logado" na empresa informada (null = sem empresa, ex.: página pública).</summary>
    public AppDbContext Contexto(Guid? empresaId = null) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(Conexao).Options, new EmpresaFixa(empresaId));

    private sealed class EmpresaFixa(Guid? id) : IEmpresaAtual
    {
        public Guid? EmpresaId => id;
    }
}
