"use client";

import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { useState } from "react";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { useSessao } from "@/lib/api/sessao";
import { aplicarErrosDaApi } from "@/lib/formularios";
import { email } from "@/lib/validacoes";
import { useHidratado } from "@/lib/hidratado";
import { Botao } from "@/components/ui/botao";
import { CampoTexto, ErroFormulario } from "@/components/ui/campos";

const esquema = z.object({ email, senha: z.string().min(1, "Informe a senha.") });
type Dados = z.infer<typeof esquema>;

/** Só aceita voltar para dentro do painel (evita redirecionar para outro site). */
function destinoSeguro(volta: string | null) {
  return volta?.startsWith("/painel") ? volta : "/painel";
}

export function FormularioEntrar() {
  const hidratado = useHidratado();
  const { entrar } = useSessao();
  const router = useRouter();
  const volta = useSearchParams().get("volta");
  const [erroGeral, setErroGeral] = useState<string | null>(null);
  const { register, handleSubmit, setError, formState: { errors, isSubmitting } } =
    useForm<Dados>({ resolver: zodResolver(esquema), defaultValues: { email: "", senha: "" } });

  const enviar = handleSubmit(async ({ email, senha }) => {
    setErroGeral(null);
    try {
      await entrar(email, senha);
      router.replace(destinoSeguro(volta));
    } catch (erro) {
      setErroGeral(aplicarErrosDaApi(erro, setError, ["email", "senha"]));
    }
  });

  return (
    <form onSubmit={enviar} method="post" noValidate className="space-y-4">
      <ErroFormulario mensagem={erroGeral} />
      <CampoTexto rotulo="E-mail" type="email" autoComplete="email" autoFocus erro={errors.email?.message} {...register("email")} />
      <CampoTexto rotulo="Senha" type="password" autoComplete="current-password" erro={errors.senha?.message} {...register("senha")} />
      <div className="flex justify-end">
        <Link href="/esqueci-senha" className="text-sm font-medium text-marca-700 hover:underline">Esqueci a senha</Link>
      </div>
      <Botao type="submit" carregando={isSubmitting} disabled={!hidratado} className="w-full">Entrar</Botao>
    </form>
  );
}
