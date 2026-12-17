using AgendaFlow.Application.Abstracoes;
using Microsoft.Extensions.Logging;

namespace AgendaFlow.Infrastructure.Email;

/// <summary>
/// "Envia" escrevendo no log da API: desenvolvimento e testes. Com Email:Smtp:Host configurado, entra o SMTP
/// (<see cref="EnviadorEmailSmtp"/>); a troca é só no registro de dependências.
/// </summary>
internal sealed class EnviadorEmailLog(ILogger<EnviadorEmailLog> log) : IEnviadorEmail
{
    public Task EnviarAsync(MensagemEmail mensagem, CancellationToken ct = default)
    {
        log.LogInformation("E-mail (não enviado, só registrado) para {Para}: {Assunto}\n{Texto}",
            mensagem.Para, mensagem.Assunto, mensagem.Texto);
        return Task.CompletedTask;
    }
}
