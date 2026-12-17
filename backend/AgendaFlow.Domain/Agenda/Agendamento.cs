using AgendaFlow.Domain.Comum;
using AgendaFlow.Domain.Servicos;

namespace AgendaFlow.Domain.Agenda;

/// <summary>
/// Um horário marcado: cliente + profissional + serviço.
/// Preço e duração são copiados do serviço na hora de agendar: mudar o serviço depois não altera o histórico.
/// A checagem de conflito com outros agendamentos fica na Application (precisa do banco e de trava).
/// </summary>
public sealed class Agendamento : IPertenceAEmpresa
{
    public const int ObservacoesMaximo = 1000;
    public const int MotivoMaximo = 300;

    public Guid Id { get; private set; }
    public Guid EmpresaId { get; private set; }
    public Guid ClienteId { get; private set; }
    public Guid ProfissionalId { get; private set; }
    public Guid ServicoId { get; private set; }

    /// <summary>Início do atendimento (UTC).</summary>
    public DateTimeOffset Inicio { get; private set; }
    /// <summary>Fim do atendimento visto pelo cliente (UTC).</summary>
    public DateTimeOffset Fim { get; private set; }
    /// <summary>Até quando a agenda do profissional fica ocupada (fim + intervalo do serviço).</summary>
    public DateTimeOffset OcupadoAte { get; private set; }

    public decimal Preco { get; private set; }
    public StatusAgendamento Status { get; private set; }
    public OrigemAgendamento Origem { get; private set; }
    public string? Observacoes { get; private set; }

    public DateTimeOffset CriadoEm { get; private set; }
    public DateTimeOffset? CanceladoEm { get; private set; }
    public string? MotivoCancelamento { get; private set; }

    /// <summary>
    /// Hash (SHA-256) do código secreto que o cliente recebe ao marcar pela página pública, para ver e cancelar
    /// sem login. Só o hash fica no banco: quem lê o banco não consegue montar o link.
    /// </summary>
    public byte[]? CodigoClienteHash { get; private set; }

    /// <summary>Controle de concorrência otimista (rowversion no SQL Server).</summary>
    public byte[] Versao { get; private set; } = [];

    private Agendamento() { } // EF Core

    public Agendamento(
        Guid empresaId, Guid clienteId, Guid profissionalId, Servico servico,
        DateTimeOffset inicio, OrigemAgendamento origem, bool jaConfirmado, string? observacoes, DateTimeOffset agora)
    {
        if (servico.EmpresaId != empresaId)
            throw new RegraDeNegocioException("Serviço de outra empresa.");
        if (!servico.Ativo)
            throw new RegraDeNegocioException("Este serviço não está mais disponível.");
        if (observacoes?.Length > ObservacoesMaximo)
            throw new RegraDeNegocioException($"As observações podem ter até {ObservacoesMaximo} caracteres.");

        EmpresaId = empresaId;
        ClienteId = clienteId;
        ProfissionalId = profissionalId;
        ServicoId = servico.Id;
        Inicio = inicio.ToUniversalTime();
        Fim = Inicio.AddMinutes(servico.DuracaoMinutos);
        OcupadoAte = Inicio + servico.TempoNaAgenda;
        Preco = servico.Preco;
        Origem = origem;
        Status = jaConfirmado ? StatusAgendamento.Confirmado : StatusAgendamento.Pendente;
        Observacoes = string.IsNullOrWhiteSpace(observacoes) ? null : observacoes.Trim();
        CriadoEm = agora;
    }

    /// <summary>
    /// Muda o horário e/ou o profissional, mantendo a duração e o intervalo copiados na marcação.
    /// A conferência de disponibilidade fica com quem chama (precisa do banco e da trava).
    /// </summary>
    public void Remarcar(Guid profissionalId, DateTimeOffset inicio)
    {
        if (Status is not (StatusAgendamento.Pendente or StatusAgendamento.Confirmado))
            throw new RegraDeNegocioException("Só agendamentos pendentes ou confirmados podem ser remarcados.");
        var duracao = Fim - Inicio;
        var ocupacao = OcupadoAte - Inicio;
        ProfissionalId = profissionalId;
        Inicio = inicio.ToUniversalTime();
        Fim = Inicio + duracao;
        OcupadoAte = Inicio + ocupacao;
    }

    /// <summary>Período que ocupa na agenda do profissional (inclui o intervalo após o serviço).</summary>
    public Intervalo Ocupacao => new(Inicio, OcupadoAte);

    /// <summary>Cancelado não ocupa horário; os demais (inclusive concluído e falta) sim.</summary>
    public bool OcupaAgenda => Status != StatusAgendamento.Cancelado;

    public void Confirmar()
    {
        if (Status != StatusAgendamento.Pendente)
            throw new RegraDeNegocioException("Só um agendamento pendente pode ser confirmado.");
        Status = StatusAgendamento.Confirmado;
    }

    public void DefinirCodigoDoCliente(byte[] hash)
    {
        if (hash.Length != 32) throw new ArgumentException("Hash SHA-256 esperado.", nameof(hash));
        CodigoClienteHash = hash;
    }

    /// <summary>O cliente pode cancelar sozinho até a antecedência mínima da empresa; depois, só falando com ela.</summary>
    public bool PodeSerCanceladoPeloCliente(TimeSpan antecedenciaMinima, DateTimeOffset agora) =>
        Status is StatusAgendamento.Pendente or StatusAgendamento.Confirmado && agora <= Inicio - antecedenciaMinima;

    public void CancelarPeloCliente(TimeSpan antecedenciaMinima, DateTimeOffset agora)
    {
        if (Status is not (StatusAgendamento.Pendente or StatusAgendamento.Confirmado))
            throw new RegraDeNegocioException("Este agendamento não pode mais ser cancelado.");
        if (!PodeSerCanceladoPeloCliente(antecedenciaMinima, agora))
            throw new RegraDeNegocioException("O prazo para cancelar pela internet já passou. Fale com a empresa.");
        Cancelar("Cancelado pelo cliente.", agora);
    }

    public void Cancelar(string? motivo, DateTimeOffset agora)
    {
        if (Status is not (StatusAgendamento.Pendente or StatusAgendamento.Confirmado))
            throw new RegraDeNegocioException("Este agendamento não pode mais ser cancelado.");
        if (motivo?.Length > MotivoMaximo)
            throw new RegraDeNegocioException($"O motivo pode ter até {MotivoMaximo} caracteres.");
        Status = StatusAgendamento.Cancelado;
        CanceladoEm = agora;
        MotivoCancelamento = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
    }

    /// <summary>Atendimento realizado. Só depois de o horário começar.</summary>
    public void Concluir(DateTimeOffset agora)
    {
        if (Status != StatusAgendamento.Confirmado)
            throw new RegraDeNegocioException("Só um agendamento confirmado pode ser concluído.");
        if (agora < Inicio)
            throw new RegraDeNegocioException("O atendimento ainda não começou.");
        Status = StatusAgendamento.Concluido;
    }

    /// <summary>O cliente faltou. Só depois de o horário começar.</summary>
    public void MarcarFalta(DateTimeOffset agora)
    {
        if (Status != StatusAgendamento.Confirmado)
            throw new RegraDeNegocioException("Só um agendamento confirmado pode ser marcado como falta.");
        if (agora < Inicio)
            throw new RegraDeNegocioException("O horário ainda não chegou.");
        Status = StatusAgendamento.NaoCompareceu;
    }
}
