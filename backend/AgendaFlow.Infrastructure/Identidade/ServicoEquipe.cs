using System.Text;
using AgendaFlow.Application.Abstracoes;
using AgendaFlow.Application.Comum;
using AgendaFlow.Application.Equipe;
using AgendaFlow.Domain.Comum;
using AgendaFlow.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace AgendaFlow.Infrastructure.Identidade;

public sealed class ServicoEquipe(
    AppDbContext db,
    UserManager<Usuario> usuarios,
    IEmpresaAtual empresa,
    IEnviadorEmail email,
    IConfiguration config,
    TimeProvider relogio) : IServicoEquipe
{
    public async Task<IReadOnlyList<MembroDaEquipe>> ListarAsync(Guid eu, CancellationToken ct = default)
    {
        var empresaId = empresa.Obrigatoria();
        // Usuários não têm o filtro global de empresa (o login precisa achá-los): filtra aqui, explícito.
        var lista = await db.Users.AsNoTracking().Where(u => u.EmpresaId == empresaId)
            .OrderBy(u => u.DesativadoEm != null).ThenBy(u => u.Nome).ThenBy(u => u.Id)
            .ToListAsync(ct);
        return [.. lista.Select(u => Membro(u, eu))];
    }

    public async Task<ConviteCriado> ConvidarAsync(Guid eu, ConviteRequest pedido, CancellationToken ct = default)
    {
        var emailInformado = pedido.Email.Trim();
        if (await usuarios.FindByEmailAsync(emailInformado) is not null)
            throw new ConflitoException("Já existe uma conta com este e-mail.");

        var usuario = new Usuario
        {
            EmpresaId = empresa.Obrigatoria(),
            Nome = pedido.Nome.Trim(),
            UserName = emailInformado,
            Email = emailInformado,
            Papel = Enum.Parse<PapelUsuario>(pedido.Papel),
            CriadoEm = relogio.GetUtcNow(),
        };
        var criado = await usuarios.CreateAsync(usuario); // sem senha: quem foi convidado cria a sua
        if (!criado.Succeeded)
            throw criado.Errors.Any(e => e.Code is nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName))
                ? new ConflitoException("Já existe uma conta com este e-mail.")
                : new ValidacaoException(new Dictionary<string, string[]> { ["email"] = [.. criado.Errors.Select(e => e.Description)] });

        return await ConviteAsync(usuario, eu, ct);
    }

    public async Task<ConviteCriado> RenovarConviteAsync(Guid eu, Guid id, CancellationToken ct = default)
    {
        var usuario = await DaEmpresaAsync(id, ct);
        if (!usuario.ConvitePendente)
            throw new RegraDeNegocioException("Esta pessoa já criou a senha. Se ela esqueceu, use \"Esqueci minha senha\" no login.");
        if (!usuario.Ativo)
            throw new RegraDeNegocioException("Reative o acesso antes de gerar um convite novo.");
        await usuarios.UpdateSecurityStampAsync(usuario); // o link anterior para de valer
        return await ConviteAsync(usuario, eu, ct);
    }

    public async Task<MembroDaEquipe> DesativarAsync(Guid eu, Guid id, CancellationToken ct = default)
    {
        if (id == eu)
            throw new RegraDeNegocioException("Você não pode desativar o seu próprio acesso.");
        var usuario = await DaEmpresaAsync(id, ct);
        if (!usuario.Ativo) return Membro(usuario, eu);

        if (usuario.Papel == PapelUsuario.Dono)
        {
            var outrosDonosAtivos = await db.Users.CountAsync(u =>
                u.EmpresaId == usuario.EmpresaId && u.Id != usuario.Id && u.Papel == PapelUsuario.Dono
                && u.DesativadoEm == null && u.PasswordHash != null, ct);
            if (outrosDonosAtivos == 0)
                throw new RegraDeNegocioException("A empresa precisa de pelo menos um dono com acesso.");
        }

        var agora = relogio.GetUtcNow();
        usuario.DesativadoEm = agora;
        await Gravar(usuarios.UpdateAsync(usuario));
        await usuarios.UpdateSecurityStampAsync(usuario); // convite ainda não aceito também para de valer
        await db.TokensRenovacao
            .Where(t => t.UsuarioId == usuario.Id && t.RevogadoEm == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevogadoEm, agora), ct);
        return Membro(usuario, eu);
    }

    public async Task<MembroDaEquipe> ReativarAsync(Guid eu, Guid id, CancellationToken ct = default)
    {
        var usuario = await DaEmpresaAsync(id, ct);
        if (usuario.Ativo) return Membro(usuario, eu);
        usuario.DesativadoEm = null;
        await Gravar(usuarios.UpdateAsync(usuario));
        return Membro(usuario, eu);
    }

    // ---------------- apoio ----------------

    private async Task<ConviteCriado> ConviteAsync(Usuario usuario, Guid eu, CancellationToken ct)
    {
        var token = await usuarios.GenerateUserTokenAsync(usuario, Convites.Provedor, Convites.Proposito);
        var codigo = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var urlFrontend = (config["App:UrlFrontend"] ?? "http://localhost:3000").TrimEnd('/');
        // Depois do # o código não chega aos logs de nenhum servidor.
        var link = $"{urlFrontend}/convite#email={Uri.EscapeDataString(usuario.Email!)}&token={codigo}";
        var expira = relogio.GetUtcNow() + Convites.Validade;

        var nomeEmpresa = await db.Empresas.Where(e => e.Id == usuario.EmpresaId).Select(e => e.Nome).SingleAsync(ct);
        await email.EnviarAsync(new MensagemEmail(
            usuario.Email!,
            $"Convite para a agenda de {nomeEmpresa}",
            $"Olá, {usuario.Nome}!\n\nVocê recebeu um convite para usar a agenda de {nomeEmpresa} no AgendaFlow. " +
            $"Para criar sua senha, abra o link abaixo (vale por {Convites.Validade.TotalDays:0} dias e uma única vez):\n{link}"), ct);

        return new ConviteCriado(Membro(usuario, eu), link, expira);
    }

    private async Task<Usuario> DaEmpresaAsync(Guid id, CancellationToken ct)
    {
        var empresaId = empresa.Obrigatoria();
        return await db.Users.FirstOrDefaultAsync(u => u.Id == id && u.EmpresaId == empresaId, ct)
            ?? throw new NaoEncontradoException("Usuário não encontrado.");
    }

    private static async Task Gravar(Task<IdentityResult> operacao)
    {
        var r = await operacao;
        if (!r.Succeeded)
            throw new ConflitoException("Este usuário foi alterado em outra tela. Recarregue e tente de novo.");
    }

    private static MembroDaEquipe Membro(Usuario u, Guid eu) => new(
        u.Id, u.Nome, u.Email ?? "", u.Papel.ToString(),
        !u.Ativo ? SituacaoUsuario.Desativado : u.ConvitePendente ? SituacaoUsuario.ConvitePendente : SituacaoUsuario.Ativo,
        u.CriadoEm, u.Id == eu);
}
