"use client";

/**
 * Sessão do painel: quem está logado e as ações de conta. Fica no layout raiz, então sobrevive à navegação
 * entre telas; um recarregamento da página recupera a sessão pelo cookie de renovação.
 */
import { createContext, use, useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from "react";
import { useQueryClient } from "@tanstack/react-query";
import { aoPerderSessao, api, definirToken, renovarSessao } from "./cliente";
import type { Sessao, UsuarioLogado } from "./tipos";

type Estado =
  | { status: "desconhecida" }      // ainda não perguntou à API
  | { status: "ativa"; usuario: UsuarioLogado }
  | { status: "ausente" };

export interface DadosCadastro {
  nomeEmpresa: string;
  slug: string | null;
  nome: string;
  email: string;
  senha: string;
}

interface ContextoSessao {
  estado: Estado;
  /**
   * Recupera a sessão pelo cookie, se ainda não souber. Devolve sempre a mesma promessa enquanto verifica,
   * para o painel poder suspender nela (use()).
   */
  garantir: () => Promise<void>;
  entrar: (email: string, senha: string) => Promise<UsuarioLogado>;
  cadastrar: (dados: DadosCadastro) => Promise<UsuarioLogado>;
  /** Quem foi convidado cria a senha pelo link e já entra. */
  aceitarConvite: (email: string, token: string, senha: string) => Promise<UsuarioLogado>;
  /** Mostra o nome novo da empresa no menu depois de salvar as configurações. */
  renomearEmpresa: (nome: string) => void;
  sair: () => Promise<void>;
}

const Contexto = createContext<ContextoSessao | null>(null);

export function ProvedorSessao({ children }: { children: ReactNode }) {
  const [estado, setEstado] = useState<Estado>({ status: "desconhecida" });
  const consultas = useQueryClient();

  const abrir = useCallback((sessao: Sessao) => {
    definirToken(sessao.tokenAcesso);
    setEstado({ status: "ativa", usuario: sessao.usuario });
    return sessao.usuario;
  }, []);

  const encerrar = useCallback(() => {
    definirToken(null);
    consultas.clear(); // nada de uma empresa fica em cache para a próxima pessoa
    setEstado({ status: "ausente" });
  }, [consultas]);

  useEffect(() => aoPerderSessao(encerrar), [encerrar]);

  const verificacao = useRef<Promise<void> | null>(null);
  const garantir = useCallback(() => {
    if (estado.status !== "desconhecida") return Promise.resolve();
    verificacao.current ??= renovarSessao()
      .catch(() => null)
      .then((sessao) => {
        if (sessao) abrir(sessao);
        else setEstado({ status: "ausente" });
      })
      .finally(() => (verificacao.current = null));
    return verificacao.current;
  }, [estado.status, abrir]);

  const entrar = useCallback(
    async (email: string, senha: string) =>
      abrir(await api<Sessao>("/api/auth/login", { method: "POST", corpo: { email, senha } })),
    [abrir],
  );

  const cadastrar = useCallback(
    async (dados: DadosCadastro) => abrir(await api<Sessao>("/api/auth/cadastro", { method: "POST", corpo: dados })),
    [abrir],
  );

  const aceitarConvite = useCallback(
    async (email: string, token: string, senha: string) =>
      abrir(await api<Sessao>("/api/auth/convite", { method: "POST", corpo: { email, token, senha } })),
    [abrir],
  );

  const renomearEmpresa = useCallback((nome: string) => {
    setEstado((atual) =>
      atual.status === "ativa" ? { status: "ativa", usuario: { ...atual.usuario, empresa: { ...atual.usuario.empresa, nome } } } : atual);
  }, []);

  const sair = useCallback(async () => {
    try {
      await api("/api/auth/sair", { method: "POST" });
    } finally {
      encerrar();
    }
  }, [encerrar]);

  const valor = useMemo(
    () => ({ estado, garantir, entrar, cadastrar, aceitarConvite, renomearEmpresa, sair }),
    [estado, garantir, entrar, cadastrar, aceitarConvite, renomearEmpresa, sair],
  );
  return <Contexto value={valor}>{children}</Contexto>;
}

export function useSessao() {
  const contexto = use(Contexto);
  if (!contexto) throw new Error("useSessao fora do ProvedorSessao.");
  return contexto;
}

/** O usuário logado. Só dentro do painel, onde a sessão já foi garantida. */
export function useUsuario(): UsuarioLogado {
  const { estado } = useSessao();
  if (estado.status !== "ativa") throw new Error("useUsuario sem sessão ativa.");
  return estado.usuario;
}
