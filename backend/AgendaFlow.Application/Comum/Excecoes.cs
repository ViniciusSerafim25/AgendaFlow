namespace AgendaFlow.Application.Comum;

/// <summary>Credenciais ou sessão inválidas. A API responde 401 com a mensagem.</summary>
public sealed class NaoAutorizadoException(string mensagem) : Exception(mensagem);

/// <summary>
/// O pedido conflita com o estado atual (e-mail já cadastrado, endereço em uso). A API responde 409;
/// <see cref="Extras"/> vão junto na resposta (ex.: uma sugestão de endereço livre).
/// </summary>
public sealed class ConflitoException(string mensagem, IReadOnlyDictionary<string, object?>? extras = null) : Exception(mensagem)
{
    public IReadOnlyDictionary<string, object?> Extras { get; } = extras ?? new Dictionary<string, object?>();
}

/// <summary>Muitas tentativas erradas: a conta está travada por um tempo. A API responde 423.</summary>
public sealed class ContaTravadaException(string mensagem) : Exception(mensagem);

/// <summary>Erros de validação por campo (ex.: senha fraca vinda do Identity). A API responde 400.</summary>
public sealed class ValidacaoException(IReadOnlyDictionary<string, string[]> erros) : Exception("Dados inválidos.")
{
    public IReadOnlyDictionary<string, string[]> Erros { get; } = erros;
}

/// <summary>O registro não existe (ou é de outra empresa, o que dá no mesmo para quem pergunta). A API responde 404.</summary>
public sealed class NaoEncontradoException(string mensagem) : Exception(mensagem);
