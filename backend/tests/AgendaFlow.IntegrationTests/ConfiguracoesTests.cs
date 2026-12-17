using System.Net;
using AgendaFlow.IntegrationTests.Infra;

namespace AgendaFlow.IntegrationTests;

public sealed class ConfiguracoesTests(BancoDeTeste banco)
{
    private static object Pedido(string versao, string nome = "Barbearia Nova", string? telefone = "(11) 3333-4444",
        bool confirmacaoAutomatica = true, int antecedencia = 120, int janela = 15) => new
    {
        nome, telefone, email = "contato@barbearia.dev", endereco = "Rua A, 10",
        confirmacaoAutomatica, antecedenciaMinimaMinutos = antecedencia, janelaMaximaDias = janela, versao,
        // Campos que não podem mudar por aqui: são ignorados.
        slug = "outro-endereco", fusoHorario = "America/Manaus",
    };

    [Fact]
    public async Task Dono_altera_dados_e_preferencias_e_a_pagina_publica_mostra()
    {
        using var dono = banco.NovaSessao();
        await dono.CadastrarAsync();
        var atual = (await dono.GetAsync("/api/empresa")).Esperar(HttpStatusCode.OK).Json;
        var slug = atual.GetProperty("slug").GetString()!;
        Assert.False(atual.GetProperty("confirmacaoAutomatica").GetBoolean());
        Assert.Equal(60, atual.GetProperty("antecedenciaMinimaMinutos").GetInt32());

        var salvo = (await dono.PutAsync("/api/empresa", Pedido(atual.GetProperty("versao").GetString()!)))
            .Esperar(HttpStatusCode.OK).Json;
        Assert.Equal("Barbearia Nova", salvo.GetProperty("nome").GetString());
        Assert.Equal(slug, salvo.GetProperty("slug").GetString());
        Assert.Equal("America/Sao_Paulo", salvo.GetProperty("fusoHorario").GetString());
        Assert.NotEqual(atual.GetProperty("versao").GetString(), salvo.GetProperty("versao").GetString());

        using var visitante = banco.NovaSessao();
        var pagina = (await visitante.GetAsync($"/api/publico/{slug}")).Esperar(HttpStatusCode.OK).Json;
        Assert.Equal("Barbearia Nova", pagina.GetProperty("nome").GetString());
        Assert.Equal("(11) 3333-4444", pagina.GetProperty("telefone").GetString());
        Assert.Equal("Rua A, 10", pagina.GetProperty("endereco").GetString());
        Assert.True(pagina.GetProperty("confirmacaoAutomatica").GetBoolean());
        Assert.Equal(120, pagina.GetProperty("antecedenciaMinimaMinutos").GetInt32());

        // A sessão também mostra o nome novo.
        Assert.Equal("Barbearia Nova", (await dono.GetAsync("/api/auth/eu")).Esperar(HttpStatusCode.OK).Json
            .GetProperty("empresa").GetProperty("nome").GetString());
    }

    [Fact]
    public async Task Salvar_com_versao_antiga_da_409_e_nao_sobrescreve()
    {
        using var dono = banco.NovaSessao();
        await dono.CadastrarAsync();
        var versao = (await dono.GetAsync("/api/empresa")).Esperar(HttpStatusCode.OK).Texto("versao")!;

        (await dono.PutAsync("/api/empresa", Pedido(versao, nome: "Primeira aba"))).Esperar(HttpStatusCode.OK);
        (await dono.PutAsync("/api/empresa", Pedido(versao, nome: "Segunda aba"))).Esperar(HttpStatusCode.Conflict);

        Assert.Equal("Primeira aba", (await dono.GetAsync("/api/empresa")).Texto("nome"));
    }

    [Fact]
    public async Task Valores_fora_da_faixa_dao_400_por_campo()
    {
        using var dono = banco.NovaSessao();
        await dono.CadastrarAsync();
        var versao = (await dono.GetAsync("/api/empresa")).Texto("versao")!;

        var erros = (await dono.PutAsync("/api/empresa", Pedido(versao, nome: "X", telefone: "123", antecedencia: -1, janela: 0)))
            .Esperar(HttpStatusCode.BadRequest).Json.GetProperty("errors");
        foreach (var campo in new[] { "nome", "telefone", "antecedenciaMinimaMinutos", "janelaMaximaDias" })
            Assert.True(erros.TryGetProperty(campo, out _), $"Faltou erro em {campo}: {erros}");
    }

    [Fact]
    public async Task Recepcao_nao_ve_configuracoes_equipe_nem_numeros_do_mes()
    {
        using var dono = banco.NovaSessao();
        await dono.CadastrarAsync();
        using var recepcao = await banco.RecepcaoDeAsync(dono);
        var versao = (await dono.GetAsync("/api/empresa")).Texto("versao")!;

        (await recepcao.GetAsync("/api/empresa")).Esperar(HttpStatusCode.Forbidden);
        (await recepcao.PutAsync("/api/empresa", Pedido(versao))).Esperar(HttpStatusCode.Forbidden);
        (await recepcao.GetAsync("/api/equipe")).Esperar(HttpStatusCode.Forbidden);
        (await recepcao.PostAsync("/api/equipe", new { nome = "Fulano", email = "f@teste.dev", papel = "Dono" })).Esperar(HttpStatusCode.Forbidden);
        (await recepcao.GetAsync("/api/dashboard/mes")).Esperar(HttpStatusCode.Forbidden);
        // O que a recepção precisa para trabalhar continua liberado.
        (await recepcao.GetAsync("/api/agendamentos/pendentes")).Esperar(HttpStatusCode.OK);
    }
}
