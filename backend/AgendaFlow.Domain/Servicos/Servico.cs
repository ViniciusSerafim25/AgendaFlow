using AgendaFlow.Domain.Comum;

namespace AgendaFlow.Domain.Servicos;

/// <summary>Serviço oferecido pela empresa (ex.: "Corte masculino", 30 min, R$ 45,00).</summary>
public sealed class Servico : IPertenceAEmpresa
{
    public const int NomeMaximo = 100;
    public const int DescricaoMaximo = 500;
    public const int DuracaoMinima = 5;
    public const int DuracaoMaxima = 8 * 60;
    public const int IntervaloMaximo = 120;

    public Guid Id { get; private set; }
    public Guid EmpresaId { get; private set; }
    public string Nome { get; private set; } = "";
    public string? Descricao { get; private set; }
    public int DuracaoMinutos { get; private set; }
    /// <summary>Tempo livre depois do atendimento (limpeza, preparo). Ocupa a agenda, mas não aparece para o cliente.</summary>
    public int IntervaloAposMinutos { get; private set; }
    public decimal Preco { get; private set; }
    public bool Ativo { get; private set; } = true;

    private Servico() { } // EF Core

    public Servico(Guid empresaId, string nome, int duracaoMinutos, decimal preco)
    {
        EmpresaId = empresaId;
        Atualizar(nome, descricao: null, duracaoMinutos, intervaloAposMinutos: 0, preco);
    }

    /// <summary>Tempo que o serviço ocupa na agenda do profissional.</summary>
    public TimeSpan TempoNaAgenda => TimeSpan.FromMinutes(DuracaoMinutos + IntervaloAposMinutos);

    public void Atualizar(string nome, string? descricao, int duracaoMinutos, int intervaloAposMinutos, decimal preco)
    {
        nome = nome.Trim();
        if (nome.Length is < 2 or > NomeMaximo)
            throw new RegraDeNegocioException($"O nome precisa ter entre 2 e {NomeMaximo} caracteres.");
        if (descricao?.Length > DescricaoMaximo)
            throw new RegraDeNegocioException($"A descrição pode ter até {DescricaoMaximo} caracteres.");
        if (duracaoMinutos is < DuracaoMinima or > DuracaoMaxima || duracaoMinutos % 5 != 0)
            throw new RegraDeNegocioException($"A duração vai de {DuracaoMinima} a {DuracaoMaxima} minutos, de 5 em 5.");
        if (intervaloAposMinutos is < 0 or > IntervaloMaximo || intervaloAposMinutos % 5 != 0)
            throw new RegraDeNegocioException($"O intervalo vai de 0 a {IntervaloMaximo} minutos, de 5 em 5.");
        if (preco < 0 || decimal.Round(preco, 2) != preco)
            throw new RegraDeNegocioException("Preço inválido.");

        Nome = nome;
        Descricao = string.IsNullOrWhiteSpace(descricao) ? null : descricao.Trim();
        DuracaoMinutos = duracaoMinutos;
        IntervaloAposMinutos = intervaloAposMinutos;
        Preco = preco;
    }

    /// <summary>Serviço inativo some da página pública e de novos agendamentos; o histórico continua.</summary>
    public void Ativar() => Ativo = true;
    public void Desativar() => Ativo = false;
}
