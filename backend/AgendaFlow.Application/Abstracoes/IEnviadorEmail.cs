namespace AgendaFlow.Application.Abstracoes;

public sealed record MensagemEmail(string Para, string Assunto, string Texto);

/// <summary>
/// Envio de e-mail. Em desenvolvimento e nos testes só registra a mensagem no log da API; com SMTP configurado
/// (Mailpit no Docker Compose, ou um provedor real) envia de verdade, sem mudar quem envia.
/// </summary>
public interface IEnviadorEmail
{
    Task EnviarAsync(MensagemEmail mensagem, CancellationToken ct = default);
}
