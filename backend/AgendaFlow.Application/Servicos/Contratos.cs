namespace AgendaFlow.Application.Servicos;

public sealed record ServicoRequest(string Nome, string? Descricao, int DuracaoMinutos, int IntervaloAposMinutos, decimal Preco);

public sealed record ServicoResponse(
    Guid Id, string Nome, string? Descricao, int DuracaoMinutos, int IntervaloAposMinutos, decimal Preco, bool Ativo);
