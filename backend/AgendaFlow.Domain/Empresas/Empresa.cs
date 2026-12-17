using AgendaFlow.Domain.Comum;

namespace AgendaFlow.Domain.Empresas;

/// <summary>
/// A empresa cliente da plataforma (tenant). Tudo o mais (clientes, serviços, agenda) pertence a uma.
/// </summary>
public sealed class Empresa
{
    public const int NomeMaximo = 120;
    public const string FusoPadrao = "America/Sao_Paulo";
    public const int TelefoneMaximo = 20;
    public const int EmailMaximo = 256;
    public const int EnderecoMaximo = 300;
    public const int AntecedenciaMaximaMinutos = 60 * 24 * 7;
    public const int JanelaMaximaPermitidaDias = 365;

    public Guid Id { get; private set; }
    public string Nome { get; private set; } = "";
    /// <summary>Endereço da página pública. Único na plataforma.</summary>
    public string Slug { get; private set; } = "";
    /// <summary>Fuso IANA. Horários de trabalho são no horário local da empresa; o banco guarda UTC.</summary>
    public string FusoHorario { get; private set; } = FusoPadrao;
    // Contato mostrado na página pública.
    public string? Telefone { get; private set; }
    public string? Email { get; private set; }
    public string? Endereco { get; private set; }

    // ---- Preferências do agendamento público ----
    /// <summary>Pedido feito pela página pública já entra confirmado (senão fica pendente).</summary>
    public bool ConfirmacaoAutomatica { get; set; }
    /// <summary>Quanto tempo antes, no mínimo, o cliente pode agendar pela página pública.</summary>
    public int AntecedenciaMinimaMinutos { get; private set; } = 60;
    /// <summary>Até quantos dias à frente a página pública mostra horários.</summary>
    public int JanelaMaximaDias { get; private set; } = 30;

    public DateTimeOffset CriadaEm { get; private set; }
    /// <summary>Concorrência otimista (rowversion): duas abas salvando as configurações não se sobrescrevem.</summary>
    public byte[] Versao { get; private set; } = [];

    private Empresa() { } // EF Core

    public Empresa(string nome, string slug, DateTimeOffset agora)
    {
        Renomear(nome);
        TrocarSlug(slug);
        CriadaEm = agora;
    }

    public void Renomear(string nome)
    {
        nome = nome.Trim();
        if (nome.Length is < 2 or > NomeMaximo)
            throw new RegraDeNegocioException($"O nome da empresa precisa ter entre 2 e {NomeMaximo} caracteres.");
        Nome = nome;
    }

    public void TrocarSlug(string slug)
    {
        if (!Empresas.Slug.EhValido(slug))
            throw new RegraDeNegocioException("Endereço inválido: use letras minúsculas, números e hífen.");
        Slug = slug;
    }

    public void DefinirFuso(string fusoIana)
    {
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(fusoIana, out _))
            throw new RegraDeNegocioException("Fuso horário desconhecido.");
        FusoHorario = fusoIana;
    }

    /// <summary>Contato da página pública. Vazio vira "não informado".</summary>
    public void DefinirContato(string? telefone, string? email, string? endereco)
    {
        telefone = Vazio(telefone);
        if (telefone is not null && !Comum.Telefone.EhValido(telefone))
            throw new RegraDeNegocioException("Telefone inválido: use DDD + número.");
        email = Vazio(email);
        endereco = Vazio(endereco);
        if (telefone?.Length > TelefoneMaximo || email?.Length > EmailMaximo || endereco?.Length > EnderecoMaximo)
            throw new RegraDeNegocioException("Contato longo demais.");
        Telefone = telefone;
        Email = email;
        Endereco = endereco;
    }

    public void DefinirJanelaPublica(int antecedenciaMinimaMinutos, int janelaMaximaDias)
    {
        if (antecedenciaMinimaMinutos is < 0 or > AntecedenciaMaximaMinutos)
            throw new RegraDeNegocioException("A antecedência mínima vai de 0 a 7 dias.");
        if (janelaMaximaDias is < 1 or > JanelaMaximaPermitidaDias)
            throw new RegraDeNegocioException("A janela de agendamento vai de 1 a 365 dias.");
        AntecedenciaMinimaMinutos = antecedenciaMinimaMinutos;
        JanelaMaximaDias = janelaMaximaDias;
    }

    private static string? Vazio(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
}
