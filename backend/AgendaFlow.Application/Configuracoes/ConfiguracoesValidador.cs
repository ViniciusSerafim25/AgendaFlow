using AgendaFlow.Domain.Comum;
using AgendaFlow.Domain.Empresas;
using FluentValidation;

namespace AgendaFlow.Application.Configuracoes;

/// <summary>Formato do pedido, com mensagens por campo. Os limites vêm da entidade, que confere de novo.</summary>
internal sealed class ConfiguracoesValidador : AbstractValidator<ConfiguracoesRequest>
{
    public ConfiguracoesValidador()
    {
        RuleFor(x => x.Nome).Must(n => n?.Trim().Length is >= 2 and <= Empresa.NomeMaximo)
            .WithMessage($"O nome precisa ter entre 2 e {Empresa.NomeMaximo} caracteres.");
        RuleFor(x => x.Telefone).Must(Telefone.EhValido).WithMessage("Telefone inválido: use DDD + número.")
            .When(x => !string.IsNullOrWhiteSpace(x.Telefone));
        RuleFor(x => x.Email).EmailAddress().WithMessage("E-mail inválido.").MaximumLength(Empresa.EmailMaximo)
            .When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Endereco).MaximumLength(Empresa.EnderecoMaximo);
        RuleFor(x => x.AntecedenciaMinimaMinutos).InclusiveBetween(0, Empresa.AntecedenciaMaximaMinutos)
            .WithMessage("A antecedência mínima vai de 0 a 7 dias.");
        RuleFor(x => x.JanelaMaximaDias).InclusiveBetween(1, Empresa.JanelaMaximaPermitidaDias)
            .WithMessage($"A janela vai de 1 a {Empresa.JanelaMaximaPermitidaDias} dias.");
        RuleFor(x => x.Versao).NotEmpty().WithMessage("Recarregue a página e tente de novo.");
    }
}
