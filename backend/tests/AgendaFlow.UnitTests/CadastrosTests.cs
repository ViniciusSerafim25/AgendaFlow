using AgendaFlow.Domain.Clientes;
using AgendaFlow.Domain.Comum;
using AgendaFlow.Domain.Empresas;
using AgendaFlow.Domain.Profissionais;
using AgendaFlow.Domain.Servicos;

namespace AgendaFlow.UnitTests;

public sealed class CadastrosTests
{
    private static readonly Guid Empresa = Guid.NewGuid();

    [Theory]
    [InlineData("Barbearia do Zé", "barbearia-do-ze")]
    [InlineData("  Clínica Veterinária São Francisco  ", "clinica-veterinaria-sao-francisco")]
    [InlineData("Studio & Estética #1", "studio-estetica-1")]
    [InlineData("---Salão---", "salao")]
    public void Slug_gerado_a_partir_do_nome(string nome, string esperado)
    {
        var slug = Slug.Gerar(nome);
        Assert.Equal(esperado, slug);
        Assert.True(Slug.EhValido(slug));
    }

    [Theory]
    [InlineData("ab")]               // curto demais
    [InlineData("Barbearia")]        // maiúscula
    [InlineData("barbearia--ze")]    // hífen duplo
    [InlineData("-barbearia")]       // começa com hífen
    [InlineData("barbearia do ze")]  // espaço
    [InlineData(null)]
    public void Slug_invalido_e_recusado(string? slug) => Assert.False(Slug.EhValido(slug));

    [Fact]
    public void Empresa_guarda_contato_aparado_e_vazio_vira_nulo()
    {
        var e = new Empresa("Barbearia do Zé", "barbearia-do-ze", DateTimeOffset.UtcNow);
        e.DefinirContato(" (11) 3333-4444 ", "  ", " Rua A, 10 ");
        Assert.Equal("(11) 3333-4444", e.Telefone);
        Assert.Null(e.Email);
        Assert.Equal("Rua A, 10", e.Endereco);
        Assert.Throws<RegraDeNegocioException>(() => e.DefinirContato("123", null, null));
        Assert.Throws<RegraDeNegocioException>(() => e.DefinirContato(null, null, new string('x', Domain.Empresas.Empresa.EnderecoMaximo + 1)));
    }

    [Fact]
    public void Empresa_recusa_fuso_desconhecido()
    {
        var empresa = new Empresa("Barbearia do Zé", "barbearia-do-ze", DateTimeOffset.UtcNow);
        empresa.DefinirFuso("America/Manaus");
        Assert.Equal("America/Manaus", empresa.FusoHorario);
        Assert.Throws<RegraDeNegocioException>(() => empresa.DefinirFuso("Marte/Olympus"));
    }

    [Fact]
    public void Cliente_guarda_o_telefone_so_com_digitos()
    {
        var c = new Cliente(Empresa, "Maria Souza", "(11) 98765-4321", " Maria@Email.com ", DateTimeOffset.UtcNow);
        Assert.Equal("11987654321", c.Telefone);
        Assert.Equal("maria@email.com", c.Email);
        Assert.Throws<RegraDeNegocioException>(() => c.Atualizar("Maria", "1234", null, null));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]      // fora do passo de 5 minutos
    [InlineData(8 * 60 + 5)]
    public void Servico_recusa_duracao_invalida(int duracao) =>
        Assert.Throws<RegraDeNegocioException>(() => new Servico(Empresa, "Corte", duracao, 45m));

    [Theory]
    [InlineData(-1)]
    [InlineData(10.555)]  // mais de 2 casas decimais
    public void Servico_recusa_preco_invalido(double preco) =>
        Assert.Throws<RegraDeNegocioException>(() => new Servico(Empresa, "Corte", 30, (decimal)preco));

    [Fact]
    public void Servico_ocupa_a_duracao_mais_o_intervalo()
    {
        var s = new Servico(Empresa, "Banho", 60, 50m);
        s.Atualizar("Banho", null, 60, 15, 50m);
        Assert.Equal(TimeSpan.FromMinutes(75), s.TempoNaAgenda);
    }

    [Fact]
    public void Profissional_aceita_faixas_com_almoco_e_recusa_sobreposicao()
    {
        var p = new Profissional(Empresa, "João");
        p.DefinirHorarios([
            (DayOfWeek.Monday, new TimeOnly(8, 0), new TimeOnly(12, 0)),
            (DayOfWeek.Monday, new TimeOnly(13, 0), new TimeOnly(18, 0)),
            (DayOfWeek.Tuesday, new TimeOnly(9, 0), new TimeOnly(17, 0)),
        ]);
        Assert.Equal(3, p.Horarios.Count);

        Assert.Throws<RegraDeNegocioException>(() => p.DefinirHorarios([
            (DayOfWeek.Monday, new TimeOnly(8, 0), new TimeOnly(12, 0)),
            (DayOfWeek.Monday, new TimeOnly(11, 0), new TimeOnly(18, 0)),
        ]));
        Assert.Equal(3, p.Horarios.Count); // a grade anterior continua
    }

    [Fact]
    public void Profissional_recusa_faixa_invertida_ou_fora_do_passo()
    {
        var p = new Profissional(Empresa, "João");
        Assert.Throws<RegraDeNegocioException>(() =>
            p.DefinirHorarios([(DayOfWeek.Monday, new TimeOnly(18, 0), new TimeOnly(8, 0))]));
        Assert.Throws<RegraDeNegocioException>(() =>
            p.DefinirHorarios([(DayOfWeek.Monday, new TimeOnly(8, 3), new TimeOnly(12, 0))]));
    }

    [Fact]
    public void Profissional_troca_a_lista_de_servicos()
    {
        var p = new Profissional(Empresa, "João");
        Guid corte = Guid.NewGuid(), barba = Guid.NewGuid(), sobrancelha = Guid.NewGuid();
        p.DefinirServicos([corte, barba]);
        p.DefinirServicos([barba, sobrancelha]);
        Assert.False(p.Faz(corte));
        Assert.True(p.Faz(barba));
        Assert.True(p.Faz(sobrancelha));
        Assert.Equal(2, p.Servicos.Count);
    }
}
