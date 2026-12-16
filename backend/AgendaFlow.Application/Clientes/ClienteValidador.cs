using AgendaFlow.Domain.Clientes;
using AgendaFlow.Domain.Comum;
using FluentValidation;

namespace AgendaFlow.Application.Clientes;

/// <summary>Formato do pedido. As regras do cliente em si ficam na entidade (<see cref="Cliente"/>).</summary>
internal sealed class ClienteValidador : AbstractValidator<ClienteRequest>
{
    public ClienteValidador()
    {
        RuleFor(x => x.Nome).NotEmpty().WithMessage("Informe o nome.")
            .MaximumLength(Cliente.NomeMaximo);
        RuleFor(x => x.Telefone).NotEmpty().WithMessage("Informe o telefone.")
            .Must(Telefone.EhValido).WithMessage("Telefone inválido: use DDD + número.");
        RuleFor(x => x.Email).EmailAddress().WithMessage("E-mail inválido.").MaximumLength(256)
            .When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Observacoes).MaximumLength(Cliente.ObservacoesMaximo);
    }
}
