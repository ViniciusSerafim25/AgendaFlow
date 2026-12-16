using AgendaFlow.Domain.Clientes;
using AgendaFlow.IntegrationTests.Infra;
using Microsoft.EntityFrameworkCore;

namespace AgendaFlow.IntegrationTests;

/// <summary>
/// Multiempresa: uma empresa nunca lê nem grava dados de outra.
/// Garantido em duas camadas: o AppDbContext (filtro e conferência) e o próprio banco (FKs compostas).
/// </summary>
public sealed class IsolamentoEntreEmpresasTests(BancoDeTeste banco)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Cada_empresa_so_enxerga_os_proprios_dados()
    {
        var a = await Cenario.CriarAsync(banco);
        var b = await Cenario.CriarAsync(banco);

        await using var db = banco.Contexto(a.Empresa.Id);
        Assert.Equal([a.Cliente.Id], await db.Clientes.Select(c => c.Id).ToListAsync(Ct));
        Assert.Equal([a.Servico.Id], await db.Servicos.Select(s => s.Id).ToListAsync(Ct));
        Assert.Equal([a.Profissional.Id], await db.Profissionais.Select(p => p.Id).ToListAsync(Ct));
        // Nem buscando pelo id da outra empresa.
        Assert.Null(await db.Clientes.FirstOrDefaultAsync(c => c.Id == b.Cliente.Id, Ct));
    }

    [Fact]
    public async Task Sem_empresa_logada_nenhum_dado_de_empresa_aparece()
    {
        var a = await Cenario.CriarAsync(banco);
        await using var db = banco.Contexto(empresaId: null);
        Assert.False(await db.Clientes.AnyAsync(c => c.Id == a.Cliente.Id, Ct));
        // A página pública vai precisar pedir explicitamente (IgnoreQueryFilters + filtro pela empresa).
        Assert.True(await db.Clientes.IgnoreQueryFilters().AnyAsync(c => c.Id == a.Cliente.Id, Ct));
    }

    [Fact]
    public async Task Gravar_dado_de_outra_empresa_e_recusado()
    {
        var a = await Cenario.CriarAsync(banco);
        var b = await Cenario.CriarAsync(banco);

        await using var db = banco.Contexto(a.Empresa.Id);
        db.Clientes.Add(new Cliente(b.Empresa.Id, "Intruso", "11900000000", null, DateTimeOffset.UtcNow));
        var erro = await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Ct));
        Assert.Contains("outra empresa", erro.Message);
    }

    [Fact]
    public async Task O_banco_recusa_agendamento_com_profissional_de_outra_empresa()
    {
        var a = await Cenario.CriarAsync(banco);
        var b = await Cenario.CriarAsync(banco);

        // Mesmo sem o filtro do contexto (sem empresa logada), a FK composta (EmpresaId, ProfissionalId) barra.
        await using var db = banco.Contexto(empresaId: null);
        db.Agendamentos.Add(a.NovoAgendamento(DateTimeOffset.UtcNow.AddDays(1), profissionalId: b.Profissional.Id));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Agendamento_valido_e_gravado_com_versao_de_concorrencia()
    {
        var a = await Cenario.CriarAsync(banco);
        await using (var db = banco.Contexto(a.Empresa.Id))
        {
            db.Agendamentos.Add(a.NovoAgendamento(DateTimeOffset.UtcNow.AddDays(1)));
            await db.SaveChangesAsync(Ct);
        }

        await using var leitura = banco.Contexto(a.Empresa.Id);
        var salvo = await leitura.Agendamentos.SingleAsync(Ct);
        Assert.Equal(45m, salvo.Preco);
        Assert.NotEmpty(salvo.Versao); // rowversion preenchido pelo SQL Server
    }

    [Fact]
    public async Task Telefone_do_cliente_e_unico_dentro_da_empresa_mas_pode_repetir_entre_empresas()
    {
        // O mesmo telefone em duas empresas diferentes: permitido.
        var a = await Cenario.CriarAsync(banco, telefoneCliente: "11955554444");
        await Cenario.CriarAsync(banco, telefoneCliente: "11955554444");

        // Duas vezes na mesma empresa: o índice único recusa.
        await using var db = banco.Contexto(a.Empresa.Id);
        db.Clientes.Add(new Cliente(a.Empresa.Id, "Outro nome", "(11) 95555-4444", null, DateTimeOffset.UtcNow));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
    }
}
