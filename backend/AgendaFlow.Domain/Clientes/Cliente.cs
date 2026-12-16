using AgendaFlow.Domain.Comum;

namespace AgendaFlow.Domain.Clientes;

/// <summary>
/// Cliente de uma empresa. O telefone é único dentro da empresa: quem agenda pela página pública
/// com um telefone já cadastrado é reconhecido como o mesmo cliente.
/// </summary>
public sealed class Cliente : IPertenceAEmpresa
{
    public const int NomeMaximo = 120;
    public const int ObservacoesMaximo = 1000;

    public Guid Id { get; private set; }
    public Guid EmpresaId { get; private set; }
    public string Nome { get; private set; } = "";
    /// <summary>Só dígitos (ver <see cref="Comum.Telefone"/>).</summary>
    public string Telefone { get; private set; } = "";
    public string? Email { get; private set; }
    public string? Observacoes { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; }

    private Cliente() { } // EF Core

    public Cliente(Guid empresaId, string nome, string telefone, string? email, DateTimeOffset agora)
    {
        EmpresaId = empresaId;
        CriadoEm = agora;
        Atualizar(nome, telefone, email, observacoes: null);
    }

    public void Atualizar(string nome, string telefone, string? email, string? observacoes)
    {
        nome = nome.Trim();
        if (nome.Length is < 2 or > NomeMaximo)
            throw new RegraDeNegocioException($"O nome precisa ter entre 2 e {NomeMaximo} caracteres.");
        if (!Comum.Telefone.EhValido(telefone))
            throw new RegraDeNegocioException("Telefone inválido.");
        if (observacoes?.Length > ObservacoesMaximo)
            throw new RegraDeNegocioException($"As observações podem ter até {ObservacoesMaximo} caracteres.");

        Nome = nome;
        Telefone = Comum.Telefone.Normalizar(telefone);
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
        Observacoes = string.IsNullOrWhiteSpace(observacoes) ? null : observacoes.Trim();
    }
}
