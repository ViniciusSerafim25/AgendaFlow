using System.Text;
using AgendaFlow.Application.Abstracoes;
using AgendaFlow.Application.Autenticacao;
using AgendaFlow.Application.Comum;
using AgendaFlow.Domain.Empresas;
using AgendaFlow.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AgendaFlow.Infrastructure.Identidade;

public sealed class ServicoAutenticacao(
    AppDbContext db,
    UserManager<Usuario> usuarios,
    GeradorTokens tokens,
    IOptions<OpcoesJwt> jwt,
    IEnviadorEmail email,
    IConfiguration config,
    TimeProvider relogio,
    ILogger<ServicoAutenticacao> log) : IServicoAutenticacao
{
    private const string CredenciaisInvalidas = "E-mail ou senha incorretos.";
    private const string SessaoInvalida = "Sua sessão expirou. Entre novamente.";
    private const string LinkInvalido = "Este link de redefinição não vale mais. Peça um novo.";
    private const string ConviteInvalido = "Este convite não vale mais. Peça um link novo a quem convidou você.";
    private const string AcessoDesativado = "Este acesso foi desativado. Fale com o dono da empresa.";

    // ---------------- Cadastro ----------------

    public async Task<SessaoAberta> CadastrarAsync(CadastroRequest pedido, CancellationToken ct = default)
    {
        var slug = string.IsNullOrWhiteSpace(pedido.Slug) ? Slug.Gerar(pedido.NomeEmpresa) : pedido.Slug.Trim();
        var emailNormalizado = usuarios.NormalizeEmail(pedido.Email.Trim());

        if (await db.Empresas.AnyAsync(e => e.Slug == slug, ct))
            throw SlugEmUso(slug, await SugerirSlugAsync(slug, ct));
        if (await db.Users.AnyAsync(u => u.NormalizedEmail == emailNormalizado, ct))
            throw EmailEmUso();

        // Empresa + dono + sessão numa transação. Com o "repetir em falha transitória" do Azure SQL ligado,
        // a transação precisa rodar dentro da estratégia de execução (que pode repeti-la inteira).
        var estrategia = db.Database.CreateExecutionStrategy();
        try
        {
            return await estrategia.ExecuteAsync(async () =>
            {
                db.ChangeTracker.Clear();
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                var agora = relogio.GetUtcNow();

                var empresa = new Empresa(pedido.NomeEmpresa, slug, agora);
                db.Empresas.Add(empresa);
                await db.SaveChangesAsync(ct);

                var dono = new Usuario
                {
                    EmpresaId = empresa.Id,
                    Nome = pedido.Nome.Trim(),
                    UserName = pedido.Email.Trim(),
                    Email = pedido.Email.Trim(),
                    Papel = PapelUsuario.Dono,
                    CriadoEm = agora,
                };
                var criado = await usuarios.CreateAsync(dono, pedido.Senha);
                if (!criado.Succeeded)
                    throw ErrosDoIdentity(criado);

                var sessao = await AbrirSessaoAsync(dono, empresa, familia: Guid.NewGuid(), ct);
                await tx.CommitAsync(ct);
                return sessao;
            });
        }
        catch (DbUpdateException e) when (e.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // Dois cadastros simultâneos com o mesmo endereço ou e-mail: o índice único decide quem fica.
            throw new ConflitoException("Este endereço ou e-mail acabou de ser cadastrado. Tente outro.");
        }
    }

    // ---------------- Login ----------------

    public async Task<SessaoAberta> EntrarAsync(LoginRequest pedido, CancellationToken ct = default)
    {
        var usuario = await usuarios.FindByEmailAsync(pedido.Email.Trim());
        if (usuario is null)
        {
            // Mesmo trabalho de conferir uma senha: pelo tempo de resposta não dá para saber quais e-mails têm conta.
            usuarios.PasswordHasher.VerifyHashedPassword(new Usuario(), HashFalso, pedido.Senha);
            throw new NaoAutorizadoException(CredenciaisInvalidas);
        }

        if (await usuarios.IsLockedOutAsync(usuario))
            throw ContaTravada();

        if (!await usuarios.CheckPasswordAsync(usuario, pedido.Senha))
        {
            await usuarios.AccessFailedAsync(usuario);
            if (await usuarios.IsLockedOutAsync(usuario))
                throw ContaTravada();
            throw new NaoAutorizadoException(CredenciaisInvalidas);
        }

        // Conferido depois da senha: quem não sabe a senha não descobre que a conta existe.
        if (!usuario.Ativo)
            throw new NaoAutorizadoException(AcessoDesativado);

        await usuarios.ResetAccessFailedCountAsync(usuario);
        var empresa = await EmpresaDoAsync(usuario, ct);
        return await AbrirSessaoAsync(usuario, empresa, familia: Guid.NewGuid(), ct);
    }

    // ---------------- Renovação ----------------

    public async Task<SessaoAberta> RenovarAsync(string tokenRenovacao, CancellationToken ct = default)
    {
        var hash = GeradorTokens.HashDe(tokenRenovacao);
        var token = await db.TokensRenovacao.AsNoTracking().FirstOrDefaultAsync(t => t.Hash == hash, ct)
            ?? throw new NaoAutorizadoException(SessaoInvalida);
        var agora = relogio.GetUtcNow();

        if (token.RevogadoEm is not null || token.ExpiraEm <= agora)
            throw new NaoAutorizadoException(SessaoInvalida);

        // Marca como usado de forma atômica: entre dois pedidos com o mesmo token, só um ganha.
        var marcados = await db.TokensRenovacao
            .Where(t => t.Id == token.Id && t.UsadoEm == null && t.RevogadoEm == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsadoEm, agora), ct);
        if (marcados == 0)
        {
            // Token já usado aparecendo de novo: foi copiado. Derruba a sessão inteira (as duas cópias).
            await RevogarFamiliaAsync(token.Familia, ct);
            log.LogWarning("Reuso de token de renovação detectado (usuário {UsuarioId}); sessão revogada.", token.UsuarioId);
            throw new NaoAutorizadoException(SessaoInvalida);
        }

        var usuario = await usuarios.FindByIdAsync(token.UsuarioId.ToString());
        if (usuario is null || !usuario.Ativo || await usuarios.IsLockedOutAsync(usuario))
        {
            await RevogarFamiliaAsync(token.Familia, ct);
            throw new NaoAutorizadoException(SessaoInvalida);
        }

        var empresa = await EmpresaDoAsync(usuario, ct);
        return await AbrirSessaoAsync(usuario, empresa, token.Familia, ct);
    }

    public async Task SairAsync(string? tokenRenovacao, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(tokenRenovacao)) return;
        var hash = GeradorTokens.HashDe(tokenRenovacao);
        var familia = await db.TokensRenovacao.Where(t => t.Hash == hash).Select(t => (Guid?)t.Familia).FirstOrDefaultAsync(ct);
        if (familia is { } f)
            await RevogarFamiliaAsync(f, ct);
    }

    public async Task<UsuarioLogado> ObterAsync(Guid usuarioId, CancellationToken ct = default)
    {
        var usuario = await usuarios.FindByIdAsync(usuarioId.ToString())
            ?? throw new NaoAutorizadoException(SessaoInvalida);
        if (!usuario.Ativo)
            throw new NaoAutorizadoException(AcessoDesativado);
        return ParaResposta(usuario, await EmpresaDoAsync(usuario, ct));
    }

    // ---------------- Senha ----------------

    public async Task EsqueciSenhaAsync(EsqueciSenhaRequest pedido, CancellationToken ct = default)
    {
        var usuario = await usuarios.FindByEmailAsync(pedido.Email.Trim());
        if (usuario is null)
        {
            log.LogInformation("Redefinição de senha pedida para um e-mail sem conta.");
            return; // a resposta é a mesma: não revela quem tem conta
        }
        if (!usuario.Ativo)
        {
            log.LogInformation("Redefinição de senha pedida para um acesso desativado (usuário {UsuarioId}).", usuario.Id);
            return;
        }

        var token = await usuarios.GeneratePasswordResetTokenAsync(usuario);
        var codigo = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        // Depois do # o código não chega aos logs de nenhum servidor.
        var urlFrontend = (config["App:UrlFrontend"] ?? "http://localhost:3000").TrimEnd('/');
        var link = $"{urlFrontend}/redefinir-senha#email={Uri.EscapeDataString(usuario.Email!)}&token={codigo}";

        await email.EnviarAsync(new MensagemEmail(
            usuario.Email!,
            "AgendaFlow: redefinir senha",
            $"Olá, {usuario.Nome}!\n\nPara criar uma senha nova, abra o link abaixo (vale por 2 horas e uma única vez):\n{link}\n\n" +
            "Se não foi você quem pediu, ignore este e-mail: sua senha continua a mesma."), ct);
    }

    public async Task RedefinirSenhaAsync(RedefinirSenhaRequest pedido, CancellationToken ct = default)
    {
        var usuario = await usuarios.FindByEmailAsync(pedido.Email.Trim())
            ?? throw LinkInvalidoErro();
        if (!usuario.Ativo)
            throw LinkInvalidoErro();

        string token;
        try
        {
            token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(pedido.Token));
        }
        catch (FormatException)
        {
            throw LinkInvalidoErro();
        }

        var resultado = await usuarios.ResetPasswordAsync(usuario, token, pedido.NovaSenha);
        if (!resultado.Succeeded)
        {
            if (resultado.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken)))
                throw LinkInvalidoErro();
            throw ErrosDoIdentity(resultado);
        }

        // Quem esqueceu a senha pode ter travado a conta tentando; e as sessões abertas (talvez de quem descobriu
        // a senha antiga) caem. Tokens de acesso já emitidos valem até expirar (no máximo alguns minutos).
        await usuarios.SetLockoutEndDateAsync(usuario, null);
        await usuarios.ResetAccessFailedCountAsync(usuario);
        await db.TokensRenovacao
            .Where(t => t.UsuarioId == usuario.Id && t.RevogadoEm == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevogadoEm, relogio.GetUtcNow()), ct);
    }

    // ---------------- Convite e troca de senha ----------------

    public async Task<SessaoAberta> AceitarConviteAsync(AceitarConviteRequest pedido, CancellationToken ct = default)
    {
        var usuario = await usuarios.FindByEmailAsync(pedido.Email.Trim());
        if (usuario is null || !usuario.Ativo || !usuario.ConvitePendente)
            throw ConviteInvalidoErro();

        string token;
        try
        {
            token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(pedido.Token));
        }
        catch (FormatException)
        {
            throw ConviteInvalidoErro();
        }
        if (!await usuarios.VerifyUserTokenAsync(usuario, Convites.Provedor, Convites.Proposito, token))
            throw ConviteInvalidoErro();

        // Criar a senha troca o security stamp: o mesmo link não serve de novo. Dois pedidos ao mesmo tempo: o
        // segundo encontra a senha já criada (ou a versão do registro mudou) e recebe "convite não vale mais".
        var resultado = await usuarios.AddPasswordAsync(usuario, pedido.Senha);
        if (!resultado.Succeeded)
        {
            if (resultado.Errors.Any(e => e.Code is nameof(IdentityErrorDescriber.UserAlreadyHasPassword)
                    or nameof(IdentityErrorDescriber.ConcurrencyFailure)))
                throw ConviteInvalidoErro();
            throw ErrosDoIdentity(resultado);
        }
        usuario.EmailConfirmed = true; // o link chegou pelo e-mail (ou por quem conhece a pessoa)
        await usuarios.UpdateAsync(usuario);

        var empresa = await EmpresaDoAsync(usuario, ct);
        return await AbrirSessaoAsync(usuario, empresa, familia: Guid.NewGuid(), ct);
    }

    public async Task TrocarSenhaAsync(Guid usuarioId, TrocarSenhaRequest pedido, string? tokenRenovacaoAtual, CancellationToken ct = default)
    {
        var usuario = await usuarios.FindByIdAsync(usuarioId.ToString());
        if (usuario is null || !usuario.Ativo)
            throw new NaoAutorizadoException(SessaoInvalida);

        var resultado = await usuarios.ChangePasswordAsync(usuario, pedido.SenhaAtual, pedido.NovaSenha);
        if (!resultado.Succeeded)
        {
            if (resultado.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch)))
                throw new ValidacaoException(new Dictionary<string, string[]> { ["senhaAtual"] = ["Senha atual incorreta."] });
            throw ErrosDoIdentity(resultado);
        }

        // As outras sessões (outro computador, talvez de quem sabia a senha antiga) caem; este navegador continua.
        Guid? familiaAtual = null;
        if (!string.IsNullOrEmpty(tokenRenovacaoAtual))
        {
            var hash = GeradorTokens.HashDe(tokenRenovacaoAtual);
            familiaAtual = await db.TokensRenovacao
                .Where(t => t.Hash == hash && t.UsuarioId == usuario.Id)
                .Select(t => (Guid?)t.Familia).FirstOrDefaultAsync(ct);
        }
        await db.TokensRenovacao
            .Where(t => t.UsuarioId == usuario.Id && t.RevogadoEm == null && t.Familia != familiaAtual)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevogadoEm, relogio.GetUtcNow()), ct);
    }

    // ---------------- Apoio ----------------

    private async Task<SessaoAberta> AbrirSessaoAsync(Usuario usuario, Empresa empresa, Guid familia, CancellationToken ct)
    {
        var agora = relogio.GetUtcNow();
        var (acesso, expiraAcesso) = tokens.TokenAcesso(usuario);
        var (valor, hash) = GeradorTokens.NovoTokenRenovacao();
        var expiraRenovacao = agora.AddDays(jwt.Value.DiasRenovacao);

        db.TokensRenovacao.Add(new TokenRenovacao
        {
            Id = Guid.CreateVersion7(),
            UsuarioId = usuario.Id,
            Hash = hash,
            Familia = familia,
            CriadoEm = agora,
            ExpiraEm = expiraRenovacao,
        });
        await db.SaveChangesAsync(ct);

        return new SessaoAberta(new SessaoResponse(acesso, expiraAcesso, ParaResposta(usuario, empresa)), valor, expiraRenovacao);
    }

    private Task RevogarFamiliaAsync(Guid familia, CancellationToken ct) =>
        db.TokensRenovacao
            .Where(t => t.Familia == familia && t.RevogadoEm == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevogadoEm, relogio.GetUtcNow()), ct);

    /// <summary>A empresa do usuário. Sem filtro de empresa: aqui ainda não há sessão aberta.</summary>
    private async Task<Empresa> EmpresaDoAsync(Usuario usuario, CancellationToken ct) =>
        await db.Empresas.AsNoTracking().FirstAsync(e => e.Id == usuario.EmpresaId, ct);

    private static UsuarioLogado ParaResposta(Usuario u, Empresa e) =>
        new(u.Id, u.Nome, u.Email ?? "", u.Papel.ToString(), new EmpresaResumo(e.Id, e.Nome, e.Slug, e.FusoHorario));

    private async Task<string> SugerirSlugAsync(string slug, CancellationToken ct)
    {
        var raiz = slug.Length > Slug.TamanhoMaximo - 3 ? slug[..(Slug.TamanhoMaximo - 3)].TrimEnd('-') : slug;
        var usados = await db.Empresas.Where(e => e.Slug.StartsWith(raiz)).Select(e => e.Slug).ToListAsync(ct);
        for (var i = 2; ; i++)
            if (!usados.Contains($"{raiz}-{i}"))
                return $"{raiz}-{i}";
    }

    private static ConflitoException SlugEmUso(string slug, string sugestao) =>
        new($"O endereço \"{slug}\" já está em uso. Que tal \"{sugestao}\"?",
            new Dictionary<string, object?> { ["sugestao"] = sugestao });

    private static ConflitoException EmailEmUso() =>
        new("Já existe uma conta com este e-mail. Entre ou recupere a senha.");

    private static ContaTravadaException ContaTravada() =>
        new("Muitas tentativas erradas. Tente de novo em 15 minutos ou redefina a senha.");

    private static Exception ErrosDoIdentity(IdentityResult r) =>
        r.Errors.Any(e => e.Code is nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName))
            ? EmailEmUso()
            : new ValidacaoException(new Dictionary<string, string[]>
            {
                ["senha"] = r.Errors.Where(e => e.Code.StartsWith("Password")).Select(e => e.Description).ToArray() is { Length: > 0 } s
                    ? s
                    : r.Errors.Select(e => e.Description).ToArray(),
            });

    private static Exception ConviteInvalidoErro() => new ValidacaoException(
        new Dictionary<string, string[]> { ["token"] = [ConviteInvalido] });

    private static Exception LinkInvalidoErro() => new ValidacaoException(
        new Dictionary<string, string[]> { ["token"] = [LinkInvalido] });

    private static readonly string HashFalso =
        new PasswordHasher<Usuario>().HashPassword(new Usuario(), Guid.NewGuid().ToString());
}
