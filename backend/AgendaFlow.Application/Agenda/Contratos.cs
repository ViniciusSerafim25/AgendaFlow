namespace AgendaFlow.Application.Agenda;

// Horários "locais" são no fuso da empresa, sem deslocamento ("2026-12-21T14:30"). No banco tudo fica em UTC.

public sealed record MarcarRequest(
    Guid ClienteId, Guid ProfissionalId, Guid ServicoId, DateTime Inicio, string? Observacoes, bool Encaixe = false);

public sealed record RemarcarRequest(Guid ProfissionalId, DateTime Inicio, byte[] Versao, bool Encaixe = false);

/// <summary>Mudança de estado (confirmar, concluir, falta) com a versão que a tela tinha.</summary>
public sealed record MudarEstadoRequest(byte[] Versao);

public sealed record CancelarRequest(byte[] Versao, string? Motivo);

public sealed record AgendamentoResponse(
    Guid Id,
    Guid ClienteId, string ClienteNome, string ClienteTelefone,
    Guid ProfissionalId, string ProfissionalNome,
    Guid ServicoId, string ServicoNome,
    DateTime Inicio, DateTime Fim, DateTime OcupadoAte, DateTimeOffset InicioUtc,
    decimal Preco, string Status, string Origem,
    string? Observacoes, string? MotivoCancelamento,
    byte[] Versao);

public sealed record HorariosDoProfissional(Guid ProfissionalId, string ProfissionalNome, IReadOnlyList<string> Horarios);

public sealed record DisponibilidadeResponse(DateOnly Data, Guid ServicoId, int DuracaoMinutos, IReadOnlyList<HorariosDoProfissional> Profissionais);

public sealed record BloqueioRequest(Guid? ProfissionalId, DateTime Inicio, DateTime Fim, string? Motivo);

public sealed record BloqueioResponse(Guid Id, Guid? ProfissionalId, string? ProfissionalNome, DateTime Inicio, DateTime Fim, string? Motivo);

/// <summary>Bloqueio criado e os agendamentos que ficaram por cima dele (para avisar os clientes).</summary>
public sealed record BloqueioCriado(BloqueioResponse Bloqueio, IReadOnlyList<AgendamentoResponse> AgendamentosAfetados);

/// <summary>Quantos pedidos esperam confirmação e os primeiros deles.</summary>
public sealed record PendentesResponse(int Total, IReadOnlyList<AgendamentoResponse> Itens);
