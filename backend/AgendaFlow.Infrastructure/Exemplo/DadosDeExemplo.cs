using AgendaFlow.Domain.Agenda;
using AgendaFlow.Domain.Clientes;
using AgendaFlow.Domain.Comum;
using AgendaFlow.Domain.Empresas;
using AgendaFlow.Domain.Profissionais;
using AgendaFlow.Domain.Servicos;
using AgendaFlow.Infrastructure.Identidade;
using AgendaFlow.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AgendaFlow.Infrastructure.Exemplo;

/// <summary>
/// Uma empresa de exemplo para testar o sistema à mão: serviços, dois profissionais com grade, clientes e a agenda
/// de seis semanas atrás até duas à frente (concluídos, faltas, cancelados, confirmados e pedidos pendentes).
/// Só roda pelo comando <c>dados-de-exemplo</c>, nunca sozinho nem pelas migrations. Não mexe em mais nada do banco.
/// </summary>
public sealed class DadosDeExemplo(AppDbContext db, UserManager<Usuario> usuarios, TimeProvider relogio, ILogger<DadosDeExemplo> log)
{
    public const string Slug = "barbearia-exemplo";
    public const string EmailDono = "dono@exemplo.dev";
    public const string EmailRecepcao = "recepcao@exemplo.dev";
    public const string Senha = "exemplo123";

    private static readonly string[] Clientes =
    [
        "Carlos Mendes", "Fernanda Rocha", "Lucas Almeida", "Juliana Castro", "Rafael Torres", "Patrícia Lima",
        "Gustavo Ribeiro", "Camila Duarte", "Bruno Martins", "Larissa Gomes", "Diego Fernandes", "Aline Barbosa",
    ];

    /// <summary>Início de cada horário possível na grade (a cada hora; o serviço mais longo ocupa 60 min).</summary>
    private static readonly TimeOnly[] Horarios = [.. new[] { 9, 10, 11, 13, 14, 15, 16, 17, 18 }.Select(h => new TimeOnly(h, 0))];

    /// <returns>false se a empresa de exemplo já existe (nada é alterado).</returns>
    public async Task<bool> CriarAsync(CancellationToken ct = default)
    {
        if (await db.Empresas.AnyAsync(e => e.Slug == Slug, ct))
        {
            log.LogWarning("A empresa de exemplo ({Slug}) já existe. Para começar do zero, apague o banco.", Slug);
            return false;
        }

        var agora = relogio.GetUtcNow();
        var estrategia = db.Database.CreateExecutionStrategy();
        await estrategia.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var empresa = new Empresa("Barbearia Exemplo", Slug, agora);
            empresa.DefinirContato("(11) 3333-4444", "contato@exemplo.dev", "Rua das Flores, 123 - Centro, São Paulo");
            db.Empresas.Add(empresa);
            await db.SaveChangesAsync(ct);

            await UsuarioAsync(empresa.Id, "Dono Exemplo", EmailDono, PapelUsuario.Dono, agora);
            await UsuarioAsync(empresa.Id, "Recepção Exemplo", EmailRecepcao, PapelUsuario.Recepcao, agora);

            var corte = Servico(empresa.Id, "Corte", "Corte na tesoura ou máquina.", 30, 10, 50m);
            var barba = Servico(empresa.Id, "Barba", "Barba com toalha quente.", 30, 0, 35m);
            var combo = Servico(empresa.Id, "Corte + barba", null, 50, 10, 80m);
            db.Servicos.AddRange(corte, barba, combo);

            var grade = Enumerable.Range(1, 6).SelectMany(d => new[]
            {
                ((DayOfWeek)d, new TimeOnly(9, 0), new TimeOnly(12, 0)),
                ((DayOfWeek)d, new TimeOnly(13, 0), new TimeOnly(19, 0)),
            }).ToList();
            var ana = new Profissional(empresa.Id, "Ana Souza");
            var bruno = new Profissional(empresa.Id, "Bruno Lima");
            ana.DefinirServicos([corte.Id, barba.Id, combo.Id]);
            bruno.DefinirServicos([corte.Id, barba.Id]);
            ana.DefinirHorarios(grade);
            bruno.DefinirHorarios(grade);
            db.Profissionais.AddRange(ana, bruno);

            var clientes = Clientes.Select((nome, i) =>
                new Cliente(empresa.Id, nome, $"119{8000_0000 + i * 1_234_567 % 9999_9999:D8}", null, agora.AddDays(-60))).ToList();
            db.Clientes.AddRange(clientes);
            await db.SaveChangesAsync(ct);

            var agendamentos = Agenda(empresa, [(ana, [corte, barba, combo]), (bruno, [corte, barba])], clientes, agora);
            db.Agendamentos.AddRange(agendamentos);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            log.LogInformation("Empresa de exemplo criada: {Quantidade} agendamentos.", agendamentos.Count);
        });
        return true;
    }

    /// <summary>
    /// Sorteio com semente fixa: a mesma data gera a mesma agenda. Cada profissional ocupa cerca de metade dos
    /// horários; um horário por hora não deixa dois atendimentos se sobreporem.
    /// </summary>
    private static List<Agendamento> Agenda(Empresa empresa, (Profissional P, Servico[] Servicos)[] equipe, List<Cliente> clientes, DateTimeOffset agora)
    {
        var fuso = HoraLocal.Fuso(empresa.FusoHorario);
        var hoje = DateOnly.FromDateTime(HoraLocal.ParaLocal(agora, fuso));
        var sorteio = new Random(hoje.DayNumber);
        var lista = new List<Agendamento>();

        for (var dia = hoje.AddDays(-42); dia <= hoje.AddDays(14); dia = dia.AddDays(1))
        {
            if (dia.DayOfWeek == DayOfWeek.Sunday) continue;
            foreach (var (profissional, servicos) in equipe)
                foreach (var hora in Horarios)
                {
                    if (sorteio.NextDouble() > 0.5) continue;
                    var inicio = HoraLocal.ParaUtc(dia.ToDateTime(hora), fuso);
                    var servico = servicos[sorteio.Next(servicos.Length)];
                    var cliente = clientes[sorteio.Next(clientes.Count)];
                    var pelaPagina = sorteio.NextDouble() < 0.3;
                    var futuro = inicio > agora;
                    // Pedidos da página ficam pendentes só no futuro próximo (os passados já teriam sido resolvidos).
                    var pendente = pelaPagina && futuro && dia <= hoje.AddDays(5) && sorteio.NextDouble() < 0.5;

                    var a = new Agendamento(empresa.Id, cliente.Id, profissional.Id, servico, inicio,
                        pelaPagina ? OrigemAgendamento.PaginaPublica : OrigemAgendamento.Painel,
                        jaConfirmado: !pendente, observacoes: null, criadoEm(inicio));

                    var sorte = sorteio.NextDouble();
                    if (sorte < 0.1) a.Cancelar("Cliente desmarcou.", criadoEm(inicio).AddHours(2));
                    else if (!futuro && !pendente) { if (sorte < 0.17) a.MarcarFalta(agora); else a.Concluir(agora); }
                    lista.Add(a);
                }
        }
        return lista;

        DateTimeOffset criadoEm(DateTimeOffset inicio) => (inicio < agora ? inicio : agora).AddDays(-3);
    }

    private static Servico Servico(Guid empresaId, string nome, string? descricao, int duracao, int intervalo, decimal preco)
    {
        var s = new Servico(empresaId, nome, duracao, preco);
        s.Atualizar(nome, descricao, duracao, intervalo, preco);
        return s;
    }

    private async Task UsuarioAsync(Guid empresaId, string nome, string email, PapelUsuario papel, DateTimeOffset agora)
    {
        var criado = await usuarios.CreateAsync(new Usuario
        {
            EmpresaId = empresaId, Nome = nome, Email = email, UserName = email, Papel = papel, CriadoEm = agora, EmailConfirmed = true,
        }, Senha);
        if (!criado.Succeeded)
            throw new InvalidOperationException($"Não foi possível criar {email}: {string.Join("; ", criado.Errors.Select(e => e.Description))}");
    }
}
