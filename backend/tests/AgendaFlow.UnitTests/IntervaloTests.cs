using AgendaFlow.Domain.Comum;

namespace AgendaFlow.UnitTests;

public sealed class IntervaloTests
{
    private static readonly DateTimeOffset Dia = new(2026, 3, 10, 0, 0, 0, TimeSpan.Zero);
    private static Intervalo De(int horaInicio, int minutoInicio, int horaFim, int minutoFim) =>
        new(Dia.AddHours(horaInicio).AddMinutes(minutoInicio), Dia.AddHours(horaFim).AddMinutes(minutoFim));

    [Theory]
    [InlineData(9, 0, 10, 0, 9, 30, 10, 30, true)]   // sobreposição parcial
    [InlineData(9, 0, 10, 0, 9, 15, 9, 45, true)]    // um dentro do outro
    [InlineData(9, 0, 10, 0, 9, 0, 10, 0, true)]     // iguais
    [InlineData(9, 0, 10, 0, 10, 0, 11, 0, false)]   // encostam: 10h termina um, começa o outro
    [InlineData(9, 0, 10, 0, 8, 0, 9, 0, false)]     // encostam pelo outro lado
    [InlineData(9, 0, 10, 0, 11, 0, 12, 0, false)]   // separados
    public void Conflito_considera_o_fim_aberto(
        int hi1, int mi1, int hf1, int mf1, int hi2, int mi2, int hf2, int mf2, bool conflita)
    {
        var a = De(hi1, mi1, hf1, mf1);
        var b = De(hi2, mi2, hf2, mf2);
        Assert.Equal(conflita, a.Conflita(b));
        Assert.Equal(conflita, b.Conflita(a)); // simétrico
    }

    [Fact]
    public void Cabe_em_exige_estar_inteiro_dentro()
    {
        var expediente = De(8, 0, 12, 0);
        Assert.True(De(8, 0, 9, 0).CabeEm(expediente));
        Assert.True(De(11, 0, 12, 0).CabeEm(expediente));
        Assert.False(De(11, 30, 12, 30).CabeEm(expediente)); // passa do fim do expediente
        Assert.False(De(7, 45, 8, 45).CabeEm(expediente));
    }

    [Fact]
    public void Fim_antes_do_inicio_e_recusado()
    {
        Assert.Throws<RegraDeNegocioException>(() => De(10, 0, 9, 0));
        Assert.Throws<RegraDeNegocioException>(() => De(10, 0, 10, 0));
    }
}
