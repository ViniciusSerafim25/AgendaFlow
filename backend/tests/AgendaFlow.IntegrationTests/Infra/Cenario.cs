using AgendaFlow.Domain.Agenda;
using AgendaFlow.Domain.Clientes;
using AgendaFlow.Domain.Empresas;
using AgendaFlow.Domain.Profissionais;
using AgendaFlow.Domain.Servicos;

namespace AgendaFlow.IntegrationTests.Infra;

/// <summary>Uma empresa com um cliente, um serviço e um profissional, gravados no banco.</summary>
public sealed record Cenario(Empresa Empresa, Cliente Cliente, Servico Servico, Profissional Profissional)
{
    public static async Task<Cenario> CriarAsync(BancoDeTeste banco, string? telefoneCliente = null)
    {
        var agora = DateTimeOffset.UtcNow;
        var sufixo = Guid.NewGuid().ToString("N")[..8];
        var empresa = new Empresa($"Empresa {sufixo}", $"empresa-{sufixo}", agora);

        await using (var db = banco.Contexto())
        {
            db.Empresas.Add(empresa);
            await db.SaveChangesAsync();
        }

        await using var daEmpresa = banco.Contexto(empresa.Id);
        var cliente = new Cliente(empresa.Id, "Cliente Teste", telefoneCliente ?? "11987654321", null, agora);
        var servico = new Servico(empresa.Id, "Corte", 30, 45m);
        var profissional = new Profissional(empresa.Id, "Profissional Teste");
        daEmpresa.AddRange(cliente, servico, profissional);
        await daEmpresa.SaveChangesAsync();

        return new Cenario(empresa, cliente, servico, profissional);
    }

    public Agendamento NovoAgendamento(DateTimeOffset inicio, Guid? profissionalId = null) =>
        new(Empresa.Id, Cliente.Id, profissionalId ?? Profissional.Id, Servico, inicio,
            OrigemAgendamento.Painel, jaConfirmado: true, observacoes: null, DateTimeOffset.UtcNow);
}
