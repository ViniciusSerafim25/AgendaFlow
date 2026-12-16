using AgendaFlow.Application.Abstracoes;
using Microsoft.Extensions.Logging;

namespace AgendaFlow.Infrastructure.Email;

/// <summary>
/// "Envia" escrevendo no log da API. Provisório até a etapa de produção, quando entra um provedor real
/// (a troca é só no registro de dependências).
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
