using System.Net;
using AgendaFlow.Domain.Agenda;
using AgendaFlow.IntegrationTests.Infra;
using Microsoft.EntityFrameworkCore;

namespace AgendaFlow.IntegrationTests;

public sealed class ClientesTests(BancoDeTeste banco)
{
    private static object Cliente(string nome = "Maria Souza", string telefone = "(11) 98765-4321", string? email = null) =>
        new { nome, telefone, email, observacoes = (string?)null };

    [Fact]
    public async Task Cadastra_consulta_edita_e_exclui()
    {
        using var s = banco.NovaSessao();
        await s.CadastrarAsync();

        var criado = (await s.PostAsync("/api/clientes", new
        {
            nome = "  Maria Souza ",
            telefone = "(11) 98765-4321",
            email = "Maria@Exemplo.com",
            observacoes = "Prefere a tarde",
        })).Esperar(HttpStatusCode.Created);
        var id = Sessao.IdDe(criado);
        Assert.Equal("Maria Souza", criado.Texto("nome"));
        Assert.Equal("11987654321", criado.Texto("telefone"));   // só dígitos
        Assert.Equal("maria@exemplo.com", criado.Texto("email"));
        Assert.Equal("Prefere a tarde", criado.Texto("observacoes"));
        Assert.EndsWith($"/api/clientes/{id}", criado.Http.Headers.Location?.ToString());

        Assert.Equal("Maria Souza", (await s.GetAsync($"/api/clientes/{id}")).Esperar(HttpStatusCode.OK).Texto("nome"));

        var editado = (await s.PutAsync($"/api/clientes/{id}", Cliente("Maria S. Lima", "11 3333-4444")))
            .Esperar(HttpStatusCode.OK);
        Assert.Equal("1133334444", editado.Texto("telefone"));
        Assert.Null(editado.Texto("observacoes"));

        (await s.DeleteAsync($"/api/clientes/{id}")).Esperar(HttpStatusCode.NoContent);
        (await s.GetAsync($"/api/clientes/{id}")).Esperar(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Busca_por_nome_email_ou_telefone_com_paginacao()
    {
        using var s = banco.NovaSessao();
        await s.CadastrarAsync();
        (await s.PostAsync("/api/clientes", Cliente("Ana Paula", "11900000001", "ana@x.com"))).Esperar(HttpStatusCode.Created);
        (await s.PostAsync("/api/clientes", Cliente("Bruno Lima", "21900000002", "bruno@y.com"))).Esperar(HttpStatusCode.Created);
        (await s.PostAsync("/api/clientes", Cliente("Carla Dias", "11900000003"))).Esperar(HttpStatusCode.Created);

        async Task<string[]> Nomes(string url) =>
            [.. (await s.GetAsync(url)).Esperar(HttpStatusCode.OK).Json.GetProperty("itens").EnumerateArray()
                .Select(c => c.GetProperty("nome").GetString()!)];

        Assert.Equal(["Ana Paula", "Bruno Lima", "Carla Dias"], await Nomes("/api/clientes"));
        Assert.Equal(["Bruno Lima"], await Nomes("/api/clientes?busca=lima"));
        Assert.Equal(["Bruno Lima"], await Nomes("/api/clientes?busca=bruno@"));
        Assert.Equal(["Bruno Lima"], await Nomes("/api/clientes?busca=(21)%209"));   // telefone com máscara
        Assert.Equal(["Ana Paula", "Carla Dias"], await Nomes("/api/clientes?busca=119000"));

        var pagina2 = (await s.GetAsync("/api/clientes?pagina=2&tamanho=2")).Esperar(HttpStatusCode.OK).Json;
        Assert.Equal(3, pagina2.GetProperty("total").GetInt32());
        Assert.Equal(2, pagina2.GetProperty("numero").GetInt32());
        Assert.Equal("Carla Dias", pagina2.GetProperty("itens")[0].GetProperty("nome").GetString());

        // Tamanho fora da faixa é corrigido, não recusado.
        Assert.Equal(100, (await s.GetAsync("/api/clientes?tamanho=5000")).Json.GetProperty("tamanho").GetInt32());
    }

    [Fact]
    public async Task Telefone_repetido_na_mesma_empresa_e_recusado_com_o_id_do_dono_do_numero()
    {
        using var s = banco.NovaSessao();
        await s.CadastrarAsync();
        var ana = Sessao.IdDe((await s.PostAsync("/api/clientes", Cliente("Ana", "11 91111-2222"))).Esperar(HttpStatusCode.Created));
        var bia = Sessao.IdDe((await s.PostAsync("/api/clientes", Cliente("Bia", "11 93333-4444"))).Esperar(HttpStatusCode.Created));

        var r = (await s.PostAsync("/api/clientes", Cliente("Outra", "(11) 91111-2222"))).Esperar(HttpStatusCode.Conflict);
        Assert.Equal(ana.ToString(), r.Texto("clienteId"));

        // Editar a Bia para o número da Ana também não pode; manter o próprio número pode.
        (await s.PutAsync($"/api/clientes/{bia}", Cliente("Bia", "11911112222"))).Esperar(HttpStatusCode.Conflict);
        (await s.PutAsync($"/api/clientes/{bia}", Cliente("Bia Nova", "11 93333-4444"))).Esperar(HttpStatusCode.OK);

        // Outra empresa pode ter um cliente com o mesmo telefone.
        using var outra = banco.NovaSessao();
        await outra.CadastrarAsync();
        (await outra.PostAsync("/api/clientes", Cliente("Ana de lá", "11 91111-2222"))).Esperar(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Dados_invalidos_voltam_erros_por_campo()
    {
        using var s = banco.NovaSessao();
        await s.CadastrarAsync();
        var r = (await s.PostAsync("/api/clientes", new { nome = "", telefone = "123", email = "nao-e-email" }))
            .Esperar(HttpStatusCode.BadRequest);
        var erros = r.Json.GetProperty("errors");
        foreach (var campo in new[] { "nome", "telefone", "email" })
            Assert.True(erros.TryGetProperty(campo, out _), $"faltou o erro de {campo}: {erros}");

        // Regra da entidade (nome curto demais) → 422 com a mensagem.
        (await s.PostAsync("/api/clientes", Cliente("A"))).Esperar(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Cliente_com_agendamento_nao_pode_ser_excluido()
    {
        using var s = banco.NovaSessao();
        await s.CadastrarAsync();
        var clienteId = Sessao.IdDe((await s.PostAsync("/api/clientes", Cliente())).Esperar(HttpStatusCode.Created));
        var servicoId = Sessao.IdDe((await s.PostAsync("/api/servicos",
            new { nome = "Corte", descricao = (string?)null, duracaoMinutos = 30, intervaloAposMinutos = 0, preco = 45m }))
            .Esperar(HttpStatusCode.Created));
        var profissionalId = Sessao.IdDe((await s.PostAsync("/api/profissionais",
            new { nome = "João", email = (string?)null, telefone = (string?)null })).Esperar(HttpStatusCode.Created));

        // A marcação de horários chega na etapa 5; aqui o agendamento entra direto no banco.
        await using (var db = banco.Contexto(s.EmpresaId))
        {
            var servico = await db.Servicos.SingleAsync(x => x.Id == servicoId, TestContext.Current.CancellationToken);
            db.Agendamentos.Add(new Agendamento(s.EmpresaId, clienteId, profissionalId, servico,
                DateTimeOffset.UtcNow.AddDays(1), OrigemAgendamento.Painel, jaConfirmado: true, null, DateTimeOffset.UtcNow));
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        (await s.DeleteAsync($"/api/clientes/{clienteId}")).Esperar(HttpStatusCode.Conflict);
        (await s.GetAsync($"/api/clientes/{clienteId}")).Esperar(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Recepcao_cuida_dos_clientes()
    {
        using var dono = banco.NovaSessao();
        await dono.CadastrarAsync();
        using var recepcao = await banco.RecepcaoDeAsync(dono);

        var id = Sessao.IdDe((await recepcao.PostAsync("/api/clientes", Cliente())).Esperar(HttpStatusCode.Created));
        (await recepcao.PutAsync($"/api/clientes/{id}", Cliente("Maria Editada"))).Esperar(HttpStatusCode.OK);
        (await dono.GetAsync($"/api/clientes/{id}")).Esperar(HttpStatusCode.OK); // mesma empresa
        (await recepcao.DeleteAsync($"/api/clientes/{id}")).Esperar(HttpStatusCode.NoContent);
    }
}
