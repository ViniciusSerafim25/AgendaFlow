using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AgendaFlow.Infrastructure.Identidade;

/// <summary>
/// Link de convite: token do Identity com provedor próprio para durar mais que o de redefinir senha (2 horas).
/// Vale uma vez: criar a senha troca o security stamp do usuário, e o token deixa de valer.
/// </summary>
public static class Convites
{
    public const string Provedor = "Convite";
    public const string Proposito = "aceitar-convite";
    public static readonly TimeSpan Validade = TimeSpan.FromDays(3);
}

public sealed class OpcoesConvite : DataProtectionTokenProviderOptions
{
    public OpcoesConvite()
    {
        Name = Convites.Provedor;
        TokenLifespan = Convites.Validade;
    }
}

public sealed class ProvedorConvite(
    IDataProtectionProvider protecao, IOptions<OpcoesConvite> opcoes, ILogger<DataProtectorTokenProvider<Usuario>> log)
    : DataProtectorTokenProvider<Usuario>(protecao, opcoes, log);
