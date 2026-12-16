using AgendaFlow.Application.Clientes;
using AgendaFlow.Application.Comum;
using AgendaFlow.Application.Profissionais;

namespace AgendaFlow.UnitTests;

/// <summary>Formato dos pedidos (o que vira 400 antes de chegar às entidades).</summary>
public sealed class ValidadoresTests
{
    [Theory]
    [InlineData("(11) 98765-4321", null, true)]
    [InlineData("11 3333-4444", "ana@exemplo.com", true)]
    [InlineData("+55 11 98765-4321", "", true)]   // e-mail vazio = sem e-mail
    [InlineData("1234", null, false)]             // telefone curto
    [InlineData("", null, false)]
    [InlineData("11987654321", "nao-e-email", false)]
    public void Cliente(string telefone, string? email, bool valido) =>
        Assert.Equal(valido, new ClienteValidador().Validate(new ClienteRequest("Ana", telefone, email, null)).IsValid);

    [Fact]
    public void Profissional_tem_telefone_opcional_mas_valido_quando_informado()
    {
        var v = new ProfissionalValidador();
        Assert.True(v.Validate(new ProfissionalRequest("João", null, null)).IsValid);
        Assert.True(v.Validate(new ProfissionalRequest("João", null, "11 97777-6666")).IsValid);
        Assert.False(v.Validate(new ProfissionalRequest("João", null, "12")).IsValid);
        Assert.False(v.Validate(new ProfissionalRequest("", null, null)).IsValid);
    }

    [Fact]
    public void Grade_recusa_dia_da_semana_inexistente_e_lista_ausente()
    {
        var v = new HorariosDoProfissionalValidador();
        var faixa = (DayOfWeek dia) => new FaixaHorario(dia, new TimeOnly(8, 0), new TimeOnly(12, 0));
        Assert.True(v.Validate(new HorariosDoProfissionalRequest([faixa(DayOfWeek.Monday)])).IsValid);
        Assert.True(v.Validate(new HorariosDoProfissionalRequest([])).IsValid); // sem expediente
        Assert.False(v.Validate(new HorariosDoProfissionalRequest([faixa((DayOfWeek)7)])).IsValid);
        Assert.False(v.Validate(new HorariosDoProfissionalRequest(null!)).IsValid);
    }

    [Theory]
    [InlineData(null, null, 1, 20)]
    [InlineData(0, 0, 1, 1)]
    [InlineData(-3, 5000, 1, 100)]
    [InlineData(4, 50, 4, 50)]
    public void Paginacao_corrige_valores_fora_da_faixa(int? numero, int? tamanho, int numeroEsperado, int tamanhoEsperado) =>
        Assert.Equal((numeroEsperado, tamanhoEsperado), Pagina<object>.Normalizar(numero, tamanho));
}
