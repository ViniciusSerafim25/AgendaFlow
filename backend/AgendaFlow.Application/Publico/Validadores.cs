using AgendaFlow.Application.Agenda;
using AgendaFlow.Domain.Clientes;
using AgendaFlow.Domain.Comum;
using FluentValidation;

namespace AgendaFlow.Application.Publico;

internal sealed class PedidoPublicoValidador : AbstractValidator<PedidoPublico>
{
    public const int ObservacoesMaximo = 500;

    public PedidoPublicoValidador()
    {
        RuleFor(x => x.ServicoId).NotEmpty().WithMessage("Escolha o serviço.");
        RuleFor(x => x.Inicio).HorarioLocal();
        RuleFor(x => x.Nome).NotEmpty().WithMessage("Informe seu nome.")
            .Must(n => n.Trim().Length >= 2).WithMessage("Informe seu nome.")
            .MaximumLength(Cliente.NomeMaximo);
        RuleFor(x => x.Telefone).NotEmpty().WithMessage("Informe seu telefone.")
            .Must(Telefone.EhValido).WithMessage("Telefone inválido: use DDD + número.");
        RuleFor(x => x.Email).EmailAddress().WithMessage("E-mail inválido.").MaximumLength(256)
            .When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Observacoes).MaximumLength(ObservacoesMaximo);
    }
}
