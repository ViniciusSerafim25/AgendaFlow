namespace AgendaFlow.Application.Clientes;

public sealed record ClienteRequest(string Nome, string Telefone, string? Email, string? Observacoes);

public sealed record ClienteResponse(
    Guid Id, string Nome, string Telefone, string? Email, string? Observacoes, DateTimeOffset CriadoEm);
