namespace AgendaFlow.Application.Dashboard;

/// <summary>
/// Números de um período (agendamentos com início dentro dele). Total = concluídos + faltas + cancelados + em aberto.
/// Faturamento realizado: preço (copiado na marcação) dos concluídos. Em aberto: pendentes e confirmados.
/// </summary>
public sealed record NumerosDoPeriodo(
    int Total, int Concluidos, int Faltas, int Cancelados, int EmAberto,
    decimal FaturamentoRealizado, decimal FaturamentoEmAberto,
    int DaPaginaPublica, int DoPainel);

/// <summary>Atendimentos (sem cancelados) e faturamento realizado de um profissional no mês.</summary>
public sealed record NumerosDoProfissional(Guid ProfissionalId, string Nome, int Atendimentos, decimal Faturamento);

/// <summary>Serviço e quantas vezes foi marcado no mês (sem cancelados).</summary>
public sealed record ServicoProcurado(Guid ServicoId, string Nome, int Agendamentos);

/// <summary>Mês no formato "aaaa-mm", no fuso da empresa, comparado com o mês anterior.</summary>
public sealed record ResumoDoMes(
    string Mes, NumerosDoPeriodo Atual, NumerosDoPeriodo Anterior,
    IReadOnlyList<NumerosDoProfissional> Profissionais, IReadOnlyList<ServicoProcurado> Servicos);
