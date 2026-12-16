using AgendaFlow.Domain.Comum;

namespace AgendaFlow.Domain.Profissionais;

/// <summary>O profissional faz este serviço (relação muitos-para-muitos).</summary>
public sealed class ProfissionalServico : IPertenceAEmpresa
{
    public Guid EmpresaId { get; private set; }
    public Guid ProfissionalId { get; private set; }
    public Guid ServicoId { get; private set; }

    private ProfissionalServico() { } // EF Core

    internal ProfissionalServico(Guid empresaId, Guid profissionalId, Guid servicoId)
    {
        EmpresaId = empresaId;
        ProfissionalId = profissionalId;
        ServicoId = servicoId;
    }
}
