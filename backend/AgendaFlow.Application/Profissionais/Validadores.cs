using AgendaFlow.Domain.Comum;
using AgendaFlow.Domain.Profissionais;
using FluentValidation;

namespace AgendaFlow.Application.Profissionais;

internal sealed class ProfissionalValidador : AbstractValidator<ProfissionalRequest>
{
    public ProfissionalValidador()
    {
        RuleFor(x => x.Nome).NotEmpty().WithMessage("Informe o nome.").MaximumLength(Profissional.NomeMaximo);
        RuleFor(x => x.Email).EmailAddress().WithMessage("E-mail inválido.").MaximumLength(256)
            .When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Telefone).Must(Telefone.EhValido).WithMessage("Telefone inválido: use DDD + número.")
            .When(x => !string.IsNullOrWhiteSpace(x.Telefone));
    }
}

internal sealed class ServicosDoProfissionalValidador : AbstractValidator<ServicosDoProfissionalRequest>
{
    public const int Maximo = 200;

    public ServicosDoProfissionalValidador()
    {
        RuleFor(x => x.ServicoIds).Cascade(CascadeMode.Stop).NotNull().WithMessage("Informe a lista de serviços (pode ser vazia).")
            .Must(l => l.Count <= Maximo).WithMessage($"No máximo {Maximo} serviços.");
    }
}

/// <summary>Formato das faixas. Sobreposição, fim antes do início e passo de 5 min ficam com a entidade.</summary>
internal sealed class HorariosDoProfissionalValidador : AbstractValidator<HorariosDoProfissionalRequest>
{
    public const int Maximo = 50;

    public HorariosDoProfissionalValidador()
    {
        RuleFor(x => x.Faixas).Cascade(CascadeMode.Stop).NotNull().WithMessage("Informe as faixas (pode ser vazia: sem expediente).")
            .Must(l => l.Count <= Maximo).WithMessage($"No máximo {Maximo} faixas.");
        RuleForEach(x => x.Faixas).NotNull().WithMessage("Faixa vazia.").ChildRules(f =>
            f.RuleFor(x => x.DiaSemana).IsInEnum().WithMessage("Dia da semana vai de 0 (domingo) a 6 (sábado)."));
    }
}
