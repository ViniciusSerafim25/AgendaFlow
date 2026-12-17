namespace AgendaFlow.Application.Autenticacao;

// ---------- Pedidos ----------

/// <summary>Cria a empresa e o usuário dono. Sem <see cref="Slug"/>, o endereço é gerado a partir do nome.</summary>
public sealed record CadastroRequest(string NomeEmpresa, string? Slug, string Nome, string Email, string Senha);

public sealed record LoginRequest(string Email, string Senha);

public sealed record EsqueciSenhaRequest(string Email);

public sealed record RedefinirSenhaRequest(string Email, string Token, string NovaSenha);

/// <summary>Quem recebeu o convite cria a senha pelo link e já entra.</summary>
public sealed record AceitarConviteRequest(string Email, string Token, string Senha);

/// <summary>Troca a própria senha (logado). As outras sessões do usuário são encerradas.</summary>
public sealed record TrocarSenhaRequest(string SenhaAtual, string NovaSenha);

// ---------- Respostas ----------

/// <summary><c>FusoHorario</c> (IANA): a agenda mostra "hoje" e a hora atual no fuso da empresa, não no do navegador.</summary>
public sealed record EmpresaResumo(Guid Id, string Nome, string Slug, string FusoHorario);

public sealed record UsuarioLogado(Guid Id, string Nome, string Email, string Papel, EmpresaResumo Empresa);

/// <summary>
/// Sessão aberta. O token de acesso vai no corpo (o frontend guarda só em memória);
/// o de renovação vai num cookie HttpOnly e não aparece aqui.
/// </summary>
public sealed record SessaoResponse(string TokenAcesso, DateTimeOffset ExpiraEm, UsuarioLogado Usuario);

/// <summary>Resultado interno: a sessão e o token de renovação que a API coloca no cookie.</summary>
public sealed record SessaoAberta(SessaoResponse Sessao, string TokenRenovacao, DateTimeOffset RenovacaoExpiraEm);
