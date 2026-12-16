namespace AgendaFlow.Application.Abstracoes;

public sealed record MensagemEmail(string Para, string Assunto, string Texto);

/// <summary>
/// Envio de e-mail. Até a etapa de produção a implementação só registra a mensagem no log da API;
/// depois entra um provedor real sem mudar quem envia.
/// </summary>
public interface IEnviadorEmail
{
    Task EnviarAsync(MensagemEmail mensagem, CancellationToken ct = default);
}
