/**
 * Cliente HTTP do painel.
 *
 * - O token de acesso fica só em memória (nunca em localStorage): um script injetado não o encontra guardado.
 * - O token de renovação é um cookie HttpOnly que o navegador manda sozinho para /api/auth.
 * - Quando a API responde 401, renova a sessão UMA vez (mesmo com vários pedidos falhando juntos)
 *   e repete o pedido. Se a renovação falhar, avisa quem estiver ouvindo (o painel volta para o login).
 */
import type { Sessao } from "./tipos";

/** Erro da API no formato ProblemDetails. */
export class ErroApi extends Error {
  constructor(
    readonly status: number,
    readonly titulo: string,
    readonly detalhe: string | undefined,
    /** Erros por campo (400 de validação), com os nomes do JSON (camelCase). */
    readonly erros: Record<string, string[]> = {},
    /** Demais propriedades da resposta (ex.: "sugestao", "clienteId"). */
    readonly extras: Record<string, unknown> = {},
  ) {
    super(detalhe ?? titulo);
    this.name = "ErroApi";
  }
}

let tokenAcesso: string | null = null;
let renovacaoEmAndamento: Promise<Sessao | null> | null = null;
const ouvintesSessaoPerdida = new Set<() => void>();

export function definirToken(token: string | null) {
  tokenAcesso = token;
}

/** Avisado quando a sessão não pode mais ser renovada. Devolve a função para parar de ouvir. */
export function aoPerderSessao(ouvinte: () => void): () => void {
  ouvintesSessaoPerdida.add(ouvinte);
  return () => ouvintesSessaoPerdida.delete(ouvinte);
}

/**
 * Troca o cookie de renovação por uma sessão nova. Chamadas simultâneas compartilham o mesmo pedido:
 * o token de renovação é de uso único, e duas renovações em paralelo derrubariam a sessão (reuso detectado).
 */
export function renovarSessao(): Promise<Sessao | null> {
  renovacaoEmAndamento ??= (async () => {
    try {
      const resposta = await fetch("/api/auth/renovar", { method: "POST", credentials: "same-origin" });
      if (!resposta.ok) {
        tokenAcesso = null;
        return null;
      }
      const sessao = (await resposta.json()) as Sessao;
      tokenAcesso = sessao.tokenAcesso;
      return sessao;
    } finally {
      renovacaoEmAndamento = null;
    }
  })();
  return renovacaoEmAndamento;
}

interface Opcoes {
  method?: "GET" | "POST" | "PUT" | "DELETE";
  corpo?: unknown;
  sinal?: AbortSignal;
}

export async function api<T>(caminho: string, opcoes: Opcoes = {}): Promise<T> {
  let resposta = await enviar(caminho, opcoes);

  // Rotas de conta respondem 401 por credencial errada, não por token vencido: nada a renovar.
  if (resposta.status === 401 && !caminho.startsWith("/api/auth/")) {
    const sessao = await renovarSessao();
    if (!sessao) {
      ouvintesSessaoPerdida.forEach((ouvinte) => ouvinte());
      throw await erroDe(resposta);
    }
    resposta = await enviar(caminho, opcoes);
  }

  if (!resposta.ok) throw await erroDe(resposta);
  if (resposta.status === 204) return undefined as T;
  const texto = await resposta.text();
  return (texto ? JSON.parse(texto) : undefined) as T;
}

function enviar(caminho: string, { method = "GET", corpo, sinal }: Opcoes) {
  const cabecalhos: Record<string, string> = { Accept: "application/json" };
  if (corpo !== undefined) cabecalhos["Content-Type"] = "application/json";
  if (tokenAcesso) cabecalhos.Authorization = `Bearer ${tokenAcesso}`;
  return fetch(caminho, {
    method,
    headers: cabecalhos,
    body: corpo === undefined ? undefined : JSON.stringify(corpo),
    credentials: "same-origin",
    signal: sinal,
  });
}

async function erroDe(resposta: Response): Promise<ErroApi> {
  let corpo: Record<string, unknown> = {};
  try {
    corpo = (await resposta.clone().json()) as Record<string, unknown>;
  } catch {
    // Sem corpo JSON (ex.: 403 de um proxy): fica só o status.
  }
  const { title, detail, errors, ...extras } = corpo;
  for (const tecnico of ["status", "type", "traceId", "instance"]) delete extras[tecnico];
  return new ErroApi(
    resposta.status,
    // Sem detalhe, o título padrão do ASP.NET vem em inglês ("Forbidden"): usa a mensagem em português.
    typeof title === "string" && typeof detail === "string" ? title : mensagemPadrao(resposta.status),
    typeof detail === "string" ? detail : undefined,
    (errors as Record<string, string[]>) ?? {},
    extras,
  );
}

function mensagemPadrao(status: number) {
  if (status === 400) return "Confira os campos destacados.";
  if (status === 401) return "Sua sessão expirou. Entre novamente.";
  if (status === 403) return "Você não tem permissão para fazer isso.";
  if (status === 404) return "Não encontrado.";
  if (status === 429) return "Muitas tentativas. Aguarde um minuto e tente de novo.";
  if (status >= 500) return "Algo deu errado do nosso lado. Tente de novo em instantes.";
  return "Não foi possível concluir o pedido.";
}

/** Mensagem para mostrar à pessoa, a partir de qualquer erro. */
export function mensagemDoErro(erro: unknown): string {
  if (erro instanceof ErroApi) return erro.detalhe ?? erro.titulo;
  if (erro instanceof TypeError) return "Sem conexão com o servidor. Verifique a internet e tente de novo.";
  return "Algo deu errado. Tente de novo.";
}
