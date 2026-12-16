import { beforeEach, describe, expect, it, vi } from "vitest";

/** Respostas falsas do fetch, na ordem em que os pedidos chegam por rota. */
function responder(rotas: Record<string, Array<() => Response>>) {
  const chamadas: { url: string; auth: string | null }[] = [];
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string, init?: RequestInit) => {
      const headers = (init?.headers ?? {}) as Record<string, string>;
      chamadas.push({ url, auth: headers.Authorization ?? null });
      const fila = rotas[url.split("?")[0]];
      const proxima = fila?.length ? (fila.length > 1 ? fila.shift()! : fila[0]) : undefined;
      if (!proxima) throw new Error(`sem resposta para ${url}`);
      return proxima();
    }),
  );
  return chamadas;
}

const json = (status: number, corpo: unknown) => () =>
  new Response(JSON.stringify(corpo), { status, headers: { "Content-Type": "application/json" } });
const sessao = (token: string) => json(200, { tokenAcesso: token, expiraEm: "", usuario: { id: "u", nome: "Ana", email: "a@a", papel: "Dono", empresa: { id: "e", nome: "E", slug: "e" } } });

// Cada teste com o módulo zerado (token e renovação em andamento ficam em variáveis do módulo).
let modulo: typeof import("./cliente");
beforeEach(async () => {
  vi.resetModules();
  modulo = await import("./cliente");
});

describe("api", () => {
  it("manda o token de acesso no cabeçalho", async () => {
    const chamadas = responder({ "/api/servicos": [json(200, [])] });
    modulo.definirToken("abc");
    await modulo.api("/api/servicos");
    expect(chamadas[0].auth).toBe("Bearer abc");
  });

  it("com token vencido, renova uma vez e repete o pedido", async () => {
    const chamadas = responder({
      "/api/servicos": [json(401, {}), json(200, [{ id: "s1" }])],
      "/api/auth/renovar": [sessao("novo")],
    });
    modulo.definirToken("velho");
    const resultado = await modulo.api<{ id: string }[]>("/api/servicos");
    expect(resultado).toEqual([{ id: "s1" }]);
    expect(chamadas.map((c) => c.url)).toEqual(["/api/servicos", "/api/auth/renovar", "/api/servicos"]);
    expect(chamadas[2].auth).toBe("Bearer novo");
  });

  it("vários pedidos com token vencido ao mesmo tempo disparam UMA renovação", async () => {
    let liberar!: () => void;
    const segurando = new Promise<void>((r) => (liberar = r));
    const chamadas = responder({
      "/api/clientes": [json(401, {}), json(401, {}), json(401, {}), json(200, { itens: [] })],
      "/api/auth/renovar": [sessao("novo")],
    });
    const fetchOriginal = globalThis.fetch;
    // A renovação demora: os três 401 chegam antes dela terminar.
    vi.stubGlobal("fetch", vi.fn(async (url: string, init?: RequestInit) => {
      if (url === "/api/auth/renovar") await segurando;
      return fetchOriginal(url, init);
    }));

    const pedidos = [modulo.api("/api/clientes"), modulo.api("/api/clientes"), modulo.api("/api/clientes")];
    await vi.waitFor(() => expect(chamadas.filter((c) => c.url === "/api/clientes")).toHaveLength(3));
    liberar();
    await Promise.all(pedidos);

    expect(chamadas.filter((c) => c.url === "/api/auth/renovar")).toHaveLength(1);
  });

  it("se a renovação falha, avisa que a sessão acabou e rejeita com 401", async () => {
    responder({ "/api/servicos": [json(401, {})], "/api/auth/renovar": [json(401, {})] });
    const perdeu = vi.fn();
    modulo.aoPerderSessao(perdeu);
    await expect(modulo.api("/api/servicos")).rejects.toMatchObject({ status: 401 });
    expect(perdeu).toHaveBeenCalledOnce();
  });

  it("401 nas rotas de conta (senha errada) não tenta renovar", async () => {
    const chamadas = responder({ "/api/auth/login": [json(401, { title: "Não autorizado", detail: "E-mail ou senha incorretos." })] });
    await expect(modulo.api("/api/auth/login", { method: "POST", corpo: {} })).rejects.toMatchObject({
      status: 401,
      detalhe: "E-mail ou senha incorretos.",
    });
    expect(chamadas).toHaveLength(1);
  });

  it("transforma ProblemDetails em ErroApi com erros por campo e extras", async () => {
    responder({
      "/api/clientes": [json(409, { title: "Conflito", detail: "Este telefone já é do cliente Maria.", clienteId: "c1", status: 409, traceId: "x" })],
    });
    const erro = await modulo.api("/api/clientes", { method: "POST", corpo: {} }).catch((e: unknown) => e);
    expect(erro).toBeInstanceOf(modulo.ErroApi);
    expect(erro).toMatchObject({ status: 409, detalhe: "Este telefone já é do cliente Maria.", extras: { clienteId: "c1" } });
    expect((erro as InstanceType<typeof modulo.ErroApi>).extras).not.toHaveProperty("traceId");
  });

  it("403 sem detalhe vira mensagem em português", async () => {
    responder({ "/api/servicos": [json(403, { title: "Forbidden", status: 403 })] });
    const erro = await modulo.api("/api/servicos", { method: "POST", corpo: {} }).catch((e: unknown) => e);
    expect(modulo.mensagemDoErro(erro)).toBe("Você não tem permissão para fazer isso.");
  });
});
