using FluentValidation;

namespace AgendaFlow.Application.Equipe;

internal sealed class ConviteValidador : AbstractValidator<ConviteRequest>
{
    public static readonly string[] Papeis = ["Dono", "Recepcao"];

    public ConviteValidador()
    {
        RuleFor(x => x.Nome).Must(n => n?.Trim().Length is >= 2 and <= 120)
            .WithMessage("O nome precisa ter entre 2 e 120 caracteres.");
        RuleFor(x => x.Email).NotEmpty().WithMessage("Informe o e-mail.")
            .MaximumLength(256).WithMessage("E-mail longo demais.")
            .EmailAddress().WithMessage("E-mail inválido.");
        RuleFor(x => x.Papel).Must(p => Papeis.Contains(p)).WithMessage("Escolha Dono ou Recepção.");
    }
}
