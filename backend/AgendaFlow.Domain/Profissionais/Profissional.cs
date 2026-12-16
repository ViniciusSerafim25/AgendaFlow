using AgendaFlow.Domain.Comum;

namespace AgendaFlow.Domain.Profissionais;

/// <summary>Quem atende. Tem os serviços que faz e os horários em que trabalha.</summary>
public sealed class Profissional : IPertenceAEmpresa
{
    public const int NomeMaximo = 120;

    public Guid Id { get; private set; }
    public Guid EmpresaId { get; private set; }
    public string Nome { get; private set; } = "";
    public string? Email { get; private set; }
    public string? Telefone { get; private set; }
    public bool Ativo { get; private set; } = true;

    private readonly List<ProfissionalServico> _servicos = [];
    public IReadOnlyCollection<ProfissionalServico> Servicos => _servicos;

    private readonly List<HorarioTrabalho> _horarios = [];
    public IReadOnlyCollection<HorarioTrabalho> Horarios => _horarios;

    private Profissional() { } // EF Core

    public Profissional(Guid empresaId, string nome)
    {
        EmpresaId = empresaId;
        Atualizar(nome, email: null, telefone: null);
    }

    public void Atualizar(string nome, string? email, string? telefone)
    {
        nome = nome.Trim();
        if (nome.Length is < 2 or > NomeMaximo)
            throw new RegraDeNegocioException($"O nome precisa ter entre 2 e {NomeMaximo} caracteres.");
        if (!string.IsNullOrWhiteSpace(telefone) && !Comum.Telefone.EhValido(telefone))
            throw new RegraDeNegocioException("Telefone inválido.");

        Nome = nome;
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
        Telefone = string.IsNullOrWhiteSpace(telefone) ? null : Comum.Telefone.Normalizar(telefone);
    }

    /// <summary>Profissional inativo não recebe novos agendamentos; o histórico continua.</summary>
    public void Ativar() => Ativo = true;
    public void Desativar() => Ativo = false;

    /// <summary>Troca a lista de serviços que o profissional faz.</summary>
    public void DefinirServicos(IEnumerable<Guid> servicoIds)
    {
        var novos = servicoIds.ToHashSet();
        _servicos.RemoveAll(s => !novos.Contains(s.ServicoId));
        foreach (var id in novos.Where(id => _servicos.All(s => s.ServicoId != id)))
            _servicos.Add(new ProfissionalServico(EmpresaId, Id, id));
    }

    public bool Faz(Guid servicoId) => _servicos.Any(s => s.ServicoId == servicoId);

    /// <summary>
    /// Troca a grade semanal. Faixas do mesmo dia não podem se sobrepor; o almoço é o vão entre duas faixas
    /// (ex.: segunda 08:00–12:00 e 13:00–18:00).
    /// </summary>
    public void DefinirHorarios(IEnumerable<(DayOfWeek Dia, TimeOnly Inicio, TimeOnly Fim)> faixas)
    {
        var novas = faixas.Select(f => new HorarioTrabalho(EmpresaId, Id, f.Dia, f.Inicio, f.Fim)).ToList();
        foreach (var dia in novas.GroupBy(h => h.DiaSemana))
        {
            var ordenadas = dia.OrderBy(h => h.Inicio).ToList();
            for (var i = 1; i < ordenadas.Count; i++)
                if (ordenadas[i].Inicio < ordenadas[i - 1].Fim)
                    throw new RegraDeNegocioException("Há faixas de horário sobrepostas no mesmo dia.");
        }
        _horarios.Clear();
        _horarios.AddRange(novas);
    }
}
