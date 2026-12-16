namespace AgendaFlow.Api.Infra;

/// <summary>Políticas de autorização além do "precisa estar logado" (que vale para tudo por padrão).</summary>
public static class Politicas
{
    /// <summary>Só o dono da empresa (configurações, usuários).</summary>
    public const string Dono = "Dono";
}
