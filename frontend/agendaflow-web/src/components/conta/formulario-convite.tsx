"use client";

import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { useSessao } from "@/lib/api/sessao";
import { aplicarErrosDaApi } from "@/lib/formularios";
import { senha } from "@/lib/validacoes";
import { useHidratado } from "@/lib/hidratado";
import { Botao } from "@/components/ui/botao";
import { CampoTexto, ErroFormulario } from "@/components/ui/campos";

const esquema = z
  .object({ senha, confirmacao: z.string() })
  .refine((d) => d.senha === d.confirmacao, { path: ["confirmacao"], message: "As senhas não conferem." });
type Dados = z.infer<typeof esquema>;

/**
 * O link do convite traz e-mail e token no fragmento (#email=...&token=...), como o de redefinir senha:
 * o navegador não manda o fragmento a nenhum servidor. Criada a senha, a sessão abre e vai para o painel.
 */
export function FormularioConvite() {
  const hidratado = useHidratado();
  const router = useRouter();
  const { aceitarConvite } = useSessao();
  const [link, setLink] = useState<{ email: string; token: string } | null | undefined>(undefined);
  const [erroGeral, setErroGeral] = useState<string | null>(null);
  const { register, handleSubmit, setError, formState: { errors, isSubmitting } } =
    useForm<Dados>({ resolver: zodResolver(esquema), defaultValues: { senha: "", confirmacao: "" } });

  useEffect(() => {
    const parametros = new URLSearchParams(window.location.hash.slice(1));
    const email = parametros.get("email");
    const token = parametros.get("token");
    // Em desenvolvimento o efeito roda duas vezes; na segunda o fragmento já foi apagado: fica o que foi lido.
    // eslint-disable-next-line react-hooks/set-state-in-effect -- o fragmento só existe no navegador
    setLink((lido) => (email && token ? { email, token } : (lido ?? null)));
    if (email && token) history.replaceState(null, "", window.location.pathname);
  }, []);

  const enviar = handleSubmit(async (d) => {
    if (!link) return;
    setErroGeral(null);
    try {
      await aceitarConvite(link.email, link.token, d.senha);
      router.replace("/painel");
    } catch (erro) {
      setErroGeral(aplicarErrosDaApi(erro, setError, ["senha"]));
    }
  });

  if (link === undefined) return <p className="text-sm text-stone-500">Carregando…</p>;

  if (link === null)
    return <ErroFormulario mensagem="Link incompleto. Abra de novo o link que você recebeu ou peça outro a quem convidou você." />;

  return (
    <form onSubmit={enviar} method="post" noValidate className="space-y-4">
      <p className="text-sm text-stone-600">Seu acesso: <span className="font-medium text-stone-800">{link.email}</span></p>
      <ErroFormulario mensagem={erroGeral} />
      <CampoTexto rotulo="Crie uma senha" type="password" autoComplete="new-password" autoFocus dica="Pelo menos 8 caracteres." erro={errors.senha?.message} {...register("senha")} />
      <CampoTexto rotulo="Repita a senha" type="password" autoComplete="new-password" erro={errors.confirmacao?.message} {...register("confirmacao")} />
      <Botao type="submit" carregando={isSubmitting} disabled={!hidratado} className="w-full">Criar senha e entrar</Botao>
    </form>
  );
}
