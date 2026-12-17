namespace AgendaFlow.Application.Configuracoes;

/// <summary>Configurações da empresa. Slug e fuso só aparecem: trocar quebraria links e horários já marcados.</summary>
public sealed record ConfiguracoesResponse(
    string Nome, string Slug, string FusoHorario,
    string? Telefone, string? Email, string? Endereco,
    bool ConfirmacaoAutomatica, int AntecedenciaMinimaMinutos, int JanelaMaximaDias,
    byte[] Versao);

public sealed record ConfiguracoesRequest(
    string Nome,
    string? Telefone, string? Email, string? Endereco,
    bool ConfirmacaoAutomatica, int AntecedenciaMinimaMinutos, int JanelaMaximaDias,
    byte[] Versao);
