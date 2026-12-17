using AgendaFlow.Domain.Agenda;
using FluentValidation;

namespace AgendaFlow.Application.Agenda;

internal static class RegrasDeHorario
{
    /// <summary>Horário local da empresa, sem fuso: um "Z" ou "-03:00" mudaria o sentido sem ninguém perceber.</summary>
    public static IRuleBuilderOptions<T, DateTime> HorarioLocal<T>(this IRuleBuilder<T, DateTime> regra) =>
        regra
            .Must(d => d.Kind == DateTimeKind.Unspecified)
                .WithMessage("Envie o horário local da empresa, sem fuso (ex.: 2026-12-21T14:30).")
            .Must(d => d.Minute % 5 == 0 && d.Second == 0 && d.Millisecond == 0)
                .WithMessage("Use horários de 5 em 5 minutos.");

    public static IRuleBuilderOptions<T, byte[]> VersaoInformada<T>(this IRuleBuilder<T, byte[]> regra) =>
        regra.NotEmpty().WithMessage("Informe a versão do agendamento (campo versao), para não sobrescrever alterações de outra pessoa.");
}

internal sealed class MarcarValidador : AbstractValidator<MarcarRequest>
{
    public MarcarValidador()
    {
        RuleFor(x => x.ClienteId).NotEmpty().WithMessage("Escolha o cliente.");
        RuleFor(x => x.ProfissionalId).NotEmpty().WithMessage("Escolha o profissional.");
        RuleFor(x => x.ServicoId).NotEmpty().WithMessage("Escolha o serviço.");
        RuleFor(x => x.Inicio).HorarioLocal();
        RuleFor(x => x.Observacoes).MaximumLength(Agendamento.ObservacoesMaximo);
    }
}

internal sealed class RemarcarValidador : AbstractValidator<RemarcarRequest>
{
    public RemarcarValidador()
    {
        RuleFor(x => x.ProfissionalId).NotEmpty().WithMessage("Escolha o profissional.");
        RuleFor(x => x.Inicio).HorarioLocal();
        RuleFor(x => x.Versao).VersaoInformada();
    }
}

internal sealed class MudarEstadoValidador : AbstractValidator<MudarEstadoRequest>
{
    public MudarEstadoValidador() => RuleFor(x => x.Versao).VersaoInformada();
}

internal sealed class CancelarValidador : AbstractValidator<CancelarRequest>
{
    public CancelarValidador()
    {
        RuleFor(x => x.Versao).VersaoInformada();
        RuleFor(x => x.Motivo).MaximumLength(Agendamento.MotivoMaximo);
    }
}

internal sealed class BloqueioValidador : AbstractValidator<BloqueioRequest>
{
    public const int DiasMaximos = 366;

    public BloqueioValidador()
    {
        RuleFor(x => x.Inicio).HorarioLocal();
        RuleFor(x => x.Fim).HorarioLocal()
            .GreaterThan(x => x.Inicio).WithMessage("O fim precisa ser depois do início.")
            .Must((x, fim) => (fim - x.Inicio).TotalDays <= DiasMaximos).WithMessage($"Um bloqueio pode ter até {DiasMaximos} dias.");
        RuleFor(x => x.Motivo).MaximumLength(Bloqueio.MotivoMaximo);
    }
}
