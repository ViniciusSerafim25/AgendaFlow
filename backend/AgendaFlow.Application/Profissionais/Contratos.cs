namespace AgendaFlow.Application.Profissionais;

public sealed record ProfissionalRequest(string Nome, string? Email, string? Telefone);

public sealed record ServicosDoProfissionalRequest(IReadOnlyList<Guid> ServicoIds);

/// <summary>Faixa da grade semanal, no horário local da empresa. <c>DiaSemana</c>: 0 = domingo … 6 = sábado.</summary>
public sealed record FaixaHorario(DayOfWeek DiaSemana, TimeOnly Inicio, TimeOnly Fim);

public sealed record HorariosDoProfissionalRequest(IReadOnlyList<FaixaHorario> Faixas);

public sealed record ProfissionalResumo(Guid Id, string Nome, string? Email, string? Telefone, bool Ativo, IReadOnlyList<Guid> ServicoIds);

public sealed record ProfissionalDetalhe(
    Guid Id, string Nome, string? Email, string? Telefone, bool Ativo,
    IReadOnlyList<Guid> ServicoIds, IReadOnlyList<FaixaHorario> Horarios);
