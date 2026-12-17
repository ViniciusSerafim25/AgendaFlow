using System.ComponentModel.DataAnnotations;
using AgendaFlow.Application.Abstracoes;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace AgendaFlow.Infrastructure.Email;

/// <summary>Seção "Email:Smtp". Sem Host configurado, a API só escreve os e-mails no log.</summary>
public sealed class OpcoesSmtp
{
    public const string Secao = "Email:Smtp";

    public string? Host { get; set; }
    [Range(1, 65535)] public int Porta { get; set; } = 587;
    /// <summary>Usar STARTTLS/SSL. Desligado só para servidores locais (Mailpit).</summary>
    public bool Seguro { get; set; } = true;
    public string? Usuario { get; set; }
    public string? Senha { get; set; }
    public string Remetente { get; set; } = "AgendaFlow <nao-responda@agendaflow.local>";
}

/// <summary>
/// Envio por SMTP. Em uso local aponta para o Mailpit (caixa de e-mail de teste); um provedor real seria só
/// outra configuração. Falha no envio fica no log e não derruba o pedido: o convite mostra o link na tela, e
/// quem pediu "esqueci minha senha" pode pedir de novo.
/// </summary>
internal sealed class EnviadorEmailSmtp(IOptions<OpcoesSmtp> opcoes, ILogger<EnviadorEmailSmtp> log) : IEnviadorEmail
{
    public async Task EnviarAsync(MensagemEmail mensagem, CancellationToken ct = default)
    {
        var o = opcoes.Value;
        var email = new MimeMessage();
        email.From.Add(MailboxAddress.Parse(o.Remetente));
        email.To.Add(MailboxAddress.Parse(mensagem.Para));
        email.Subject = mensagem.Assunto;
        email.Body = new TextPart("plain") { Text = mensagem.Texto };

        try
        {
            using var smtp = new SmtpClient();
            await smtp.ConnectAsync(o.Host!, o.Porta, o.Seguro ? SecureSocketOptions.StartTlsWhenAvailable : SecureSocketOptions.None, ct);
            if (!string.IsNullOrEmpty(o.Usuario))
                await smtp.AuthenticateAsync(o.Usuario, o.Senha ?? "", ct);
            await smtp.SendAsync(new SendRequest(email), ct);
            await smtp.DisconnectAsync(quit: true, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogError(e, "Falha ao enviar o e-mail \"{Assunto}\".", mensagem.Assunto);
        }
    }
}
