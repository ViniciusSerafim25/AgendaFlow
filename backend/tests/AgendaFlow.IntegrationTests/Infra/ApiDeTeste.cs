using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace AgendaFlow.IntegrationTests.Infra;

/// <summary>A API de verdade, em memória, ligada ao SQL Server do container.</summary>
public sealed class ApiDeTeste(string conexao) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:AgendaFlow", conexao);
        builder.UseSetting("Banco:AplicarMigrationsAoIniciar", "true");
    }
}
