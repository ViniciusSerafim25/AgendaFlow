using AgendaFlow.Domain.Empresas;
using FluentValidation;

namespace AgendaFlow.Application.Autenticacao;

/// <summary>Regras de senha e e-mail usadas em mais de um pedido.</summary>
internal static class Regras
{
    public const int SenhaMinima = 8;
    public const int SenhaMaxima = 100;

    public static IRuleBuilderOptions<T, string> EmailValido<T>(this IRuleBuilder<T, string> regra) =>
        regra.NotEmpty().WithMessage("Informe o e-mail.")
            .MaximumLength(256).WithMessage("E-mail longo demais.")
            .EmailAddress().WithMessage("E-mail inválido.");

    public static IRuleBuilderOptions<T, string> SenhaNova<T>(this IRuleBuilder<T, string> regra) =>
        regra.NotEmpty().WithMessage("Informe a senha.")
            .MinimumLength(SenhaMinima).WithMessage($"A senha precisa ter pelo menos {SenhaMinima} caracteres.")
            .MaximumLength(SenhaMaxima).WithMessage($"A senha pode ter até {SenhaMaxima} caracteres.");
}

internal sealed class CadastroValidator : AbstractValidator<CadastroRequest>
{
    public CadastroValidator()
    {
        RuleFor(x => x.NomeEmpresa).NotEmpty().WithMessage("Informe o nome da empresa.")
            .Length(2, Empresa.NomeMaximo).WithMessage($"O nome da empresa precisa ter entre 2 e {Empresa.NomeMaximo} caracteres.");
        RuleFor(x => x.Slug!).Must(Slug.EhValido)
            .WithMessage($"Endereço inválido: use de {Slug.TamanhoMinimo} a {Slug.TamanhoMaximo} letras minúsculas, números e hífen.")
            .When(x => !string.IsNullOrWhiteSpace(x.Slug));
        // Sem endereço informado, o gerado a partir do nome precisa ser válido (ex.: nome só com símbolos).
        RuleFor(x => x.NomeEmpresa).Must(n => Slug.EhValido(Slug.Gerar(n)))
            .WithMessage("Não deu para criar um endereço a partir deste nome. Escolha um endereço.")
            .When(x => string.IsNullOrWhiteSpace(x.Slug) && !string.IsNullOrWhiteSpace(x.NomeEmpresa));
        RuleFor(x => x.Nome).NotEmpty().WithMessage("Informe o seu nome.")
            .Length(2, 120).WithMessage("O nome precisa ter entre 2 e 120 caracteres.");
        RuleFor(x => x.Email).EmailValido();
        RuleFor(x => x.Senha).SenhaNova();
    }
}

internal sealed class LoginValidator : AbstractValidator<LoginRequest>
{
    public LoginValidator()
    {
        RuleFor(x => x.Email).NotEmpty().WithMessage("Informe o e-mail.");
        RuleFor(x => x.Senha).NotEmpty().WithMessage("Informe a senha.");
    }
}

internal sealed class EsqueciSenhaValidator : AbstractValidator<EsqueciSenhaRequest>
{
    public EsqueciSenhaValidator() => RuleFor(x => x.Email).EmailValido();
}

internal sealed class RedefinirSenhaValidator : AbstractValidator<RedefinirSenhaRequest>
{
    public RedefinirSenhaValidator()
    {
        RuleFor(x => x.Email).EmailValido();
        RuleFor(x => x.Token).NotEmpty().WithMessage("Link incompleto. Copie o link inteiro do e-mail.");
        RuleFor(x => x.NovaSenha).SenhaNova();
    }
}

internal sealed class AceitarConviteValidator : AbstractValidator<AceitarConviteRequest>
{
    public AceitarConviteValidator()
    {
        RuleFor(x => x.Email).EmailValido();
        RuleFor(x => x.Token).NotEmpty().WithMessage("Link incompleto. Copie o link inteiro do convite.");
        RuleFor(x => x.Senha).SenhaNova();
    }
}

internal sealed class TrocarSenhaValidator : AbstractValidator<TrocarSenhaRequest>
{
    public TrocarSenhaValidator()
    {
        RuleFor(x => x.SenhaAtual).NotEmpty().WithMessage("Informe a senha atual.");
        RuleFor(x => x.NovaSenha).SenhaNova()
            .NotEqual(x => x.SenhaAtual).WithMessage("A senha nova precisa ser diferente da atual.");
    }
}
