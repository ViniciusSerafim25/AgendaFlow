"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { api } from "@/lib/api/cliente";
import { aplicarErrosDaApi } from "@/lib/formularios";
import { senha } from "@/lib/validacoes";
import { useHidratado } from "@/lib/hidratado";
import { Botao } from "@/components/ui/botao";
import { CampoTexto, ErroFormulario } from "@/components/ui/campos";

const esquema = z
  .object({ novaSenha: senha, confirmacao: z.string() })
  .refine((d) => d.novaSenha === d.confirmacao, { path: ["confirmacao"], message: "As senhas não conferem." });
type Dados = z.infer<typeof esquema>;

/**
 * O link do e-mail traz e-mail e token no fragmento (#email=...&token=...), que o navegador não envia
 * a nenhum servidor nem põe no Referer. Lido só no navegador, depois de montar.
 */
export function FormularioRedefinir() {
  const hidratado = useHidratado();
  const [link, setLink] = useState<{ email: string; token: string } | null | undefined>(undefined);
  const [concluido, setConcluido] = useState(false);
  const [erroGeral, setErroGeral] = useState<string | null>(null);
  const { register, handleSubmit, setError, formState: { errors, isSubmitting } } =
    useForm<Dados>({ resolver: zodResolver(esquema), defaultValues: { novaSenha: "", confirmacao: "" } });

  useEffect(() => {
    const parametros = new URLSearchParams(window.location.hash.slice(1));
    const email = parametros.get("email");
    const token = parametros.get("token");
    // Em desenvolvimento o efeito roda duas vezes; na segunda o fragmento já foi apagado: fica o que foi lido.
    // eslint-disable-next-line react-hooks/set-state-in-effect -- o fragmento só existe no navegador
    setLink((lido) => (email && token ? { email, token } : (lido ?? null)));
    // Tira o token da barra de endereço (histórico, capturas de tela).
    if (email && token) history.replaceState(null, "", window.location.pathname);
  }, []);

  const enviar = handleSubmit(async ({ novaSenha }) => {
    if (!link) return;
    setErroGeral(null);
    try {
      await api("/api/auth/redefinir-senha", { method: "POST", corpo: { ...link, novaSenha } });
      setConcluido(true);
    } catch (erro) {
      setErroGeral(aplicarErrosDaApi(erro, setError, ["novaSenha"]));
    }
  });

  if (link === undefined) return <p className="text-sm text-stone-500">Carregando…</p>;

  if (link === null)
    return (
      <ErroFormulario mensagem="Link incompleto. Abra o link do e-mail de novo ou peça outro.">
        {" "}<Link href="/esqueci-senha" className="font-medium underline">Pedir novo link</Link>
      </ErroFormulario>
    );

  if (concluido)
    return (
      <div role="status" className="space-y-4">
        <p className="rounded-lg border border-marca-200 bg-marca-50 px-4 py-3 text-sm text-marca-900">
          Senha alterada. Por segurança, as sessões abertas em outros aparelhos foram encerradas.
        </p>
        <Link href="/entrar" className="block rounded-lg bg-marca-700 px-4 py-2.5 text-center text-sm font-medium text-white hover:bg-marca-800">
          Entrar com a senha nova
        </Link>
      </div>
    );

  return (
    <form onSubmit={enviar} method="post" noValidate className="space-y-4">
      <p className="text-sm text-stone-600">Conta: <span className="font-medium text-stone-800">{link.email}</span></p>
      <ErroFormulario mensagem={erroGeral}>
        {erroGeral && <> <Link href="/esqueci-senha" className="font-medium underline">Pedir novo link</Link></>}
      </ErroFormulario>
      <CampoTexto rotulo="Nova senha" type="password" autoComplete="new-password" autoFocus dica="Pelo menos 8 caracteres." erro={errors.novaSenha?.message} {...register("novaSenha")} />
      <CampoTexto rotulo="Repita a nova senha" type="password" autoComplete="new-password" erro={errors.confirmacao?.message} {...register("confirmacao")} />
      <Botao type="submit" carregando={isSubmitting} disabled={!hidratado} className="w-full">Salvar senha nova</Botao>
    </form>
  );
}
