using AgendaFlow.Application.Comum;

namespace AgendaFlow.Application.Clientes;

public sealed record ClienteRequest(string Nome, string Telefone, string? Email, string? Observacoes);

public sealed record ClienteResponse(
    Guid Id, string Nome, string Telefone, string? Email, string? Observacoes, DateTimeOffset CriadoEm);

/// <summary>Horários no fuso da empresa. Atendimentos = concluídos; total gasto = soma deles.</summary>
public sealed record ResumoDoCliente(
    int Atendimentos, int Faltas, int Cancelados, decimal TotalGasto,
    DateTime? UltimoAtendimento, DateTime? ProximoAgendamento);

public sealed record ItemDoHistorico(
    Guid Id, DateTime Inicio, string ServicoNome, string ProfissionalNome, string Status, string Origem, decimal Preco);

public sealed record HistoricoDoCliente(ResumoDoCliente Resumo, Pagina<ItemDoHistorico> Agendamentos);
