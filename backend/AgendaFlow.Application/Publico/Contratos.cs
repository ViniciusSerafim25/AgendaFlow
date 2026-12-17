namespace AgendaFlow.Application.Publico;

// Página pública de agendamento (sem login). Horários no fuso da empresa, sem deslocamento, como no painel.
// Nada aqui expõe dados de clientes: quem só sabe um telefone não descobre nome nem histórico de ninguém.

/// <summary>Vitrine da empresa: o que dá para agendar e com quem.</summary>
public sealed record PaginaPublicaResponse(
    string Nome, string Slug, string? Telefone, string? Email, string? Endereco,
    /// <summary>Primeiro e último dia com agendamento possível (hoje e o fim da janela, no fuso da empresa).</summary>
    DateOnly PrimeiroDia, DateOnly UltimoDia,
    int AntecedenciaMinimaMinutos, bool ConfirmacaoAutomatica,
    IReadOnlyList<ServicoPublico> Servicos, IReadOnlyList<ProfissionalPublico> Profissionais);

/// <summary>Sem o intervalo depois do atendimento: é coisa interna da agenda.</summary>
public sealed record ServicoPublico(Guid Id, string Nome, string? Descricao, int DuracaoMinutos, decimal Preco);

public sealed record ProfissionalPublico(Guid Id, string Nome, IReadOnlyList<Guid> ServicoIds);

public sealed record DiasLivresResponse(Guid ServicoId, IReadOnlyList<DateOnly> Dias);

public sealed record HorariosPublicosResponse(DateOnly Data, Guid ServicoId, IReadOnlyList<string> Horarios);

/// <summary>Sem profissional = qualquer um (o servidor escolhe quem estiver livre).</summary>
public sealed record PedidoPublico(
    Guid ServicoId, Guid? ProfissionalId, DateTime Inicio,
    string Nome, string Telefone, string? Email, string? Observacoes);

/// <summary>O agendamento visto pelo cliente (pelo código do link). Sem nome nem telefone: ver o resumo da classe.</summary>
public sealed record AgendamentoPublicoResponse(
    string Status, DateTime Inicio, DateTime Fim,
    string ServicoNome, string ProfissionalNome, decimal Preco,
    bool PodeCancelar, DateTime CancelavelAte);

/// <summary>Devolvido só uma vez, ao marcar: o código não fica guardado (só o hash dele).</summary>
public sealed record MarcacaoPublicaResponse(string Codigo, AgendamentoPublicoResponse Agendamento);
