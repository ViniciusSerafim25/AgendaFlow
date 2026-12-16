using AgendaFlow.Domain.Servicos;
using FluentValidation;

namespace AgendaFlow.Application.Servicos;

/// <summary>Formato do pedido. Duração, intervalo e preço são conferidos pela entidade (<see cref="Servico"/>).</summary>
internal sealed class ServicoValidador : AbstractValidator<ServicoRequest>
{
    public ServicoValidador()
    {
        RuleFor(x => x.Nome).NotEmpty().WithMessage("Informe o nome.").MaximumLength(Servico.NomeMaximo);
        RuleFor(x => x.Descricao).MaximumLength(Servico.DescricaoMaximo);
    }
}
