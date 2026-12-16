"use client";

import { useState } from "react";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { api } from "@/lib/api/cliente";
import { aplicarErrosDaApi } from "@/lib/formularios";
import { email } from "@/lib/validacoes";
import { useHidratado } from "@/lib/hidratado";
import { Botao } from "@/components/ui/botao";
import { CampoTexto, ErroFormulario } from "@/components/ui/campos";

const esquema = z.object({ email });
type Dados = z.infer<typeof esquema>;

export function FormularioEsqueci() {
  const hidratado = useHidratado();
  const [mensagem, setMensagem] = useState<string | null>(null);
  const [erroGeral, setErroGeral] = useState<string | null>(null);
  const { register, handleSubmit, setError, formState: { errors, isSubmitting } } =
    useForm<Dados>({ resolver: zodResolver(esquema), defaultValues: { email: "" } });

  const enviar = handleSubmit(async (dados) => {
    setErroGeral(null);
    try {
      const r = await api<{ mensagem: string }>("/api/auth/esqueci-senha", { method: "POST", corpo: dados });
      setMensagem(r.mensagem);
    } catch (erro) {
      setErroGeral(aplicarErrosDaApi(erro, setError, ["email"]));
    }
  });

  if (mensagem)
    return (
      <div role="status" className="rounded-lg border border-marca-200 bg-marca-50 px-4 py-3 text-sm text-marca-900">
        {mensagem} Confira também a caixa de spam. O link vale por 2 horas.
      </div>
    );

  return (
    <form onSubmit={enviar} method="post" noValidate className="space-y-4">
      <ErroFormulario mensagem={erroGeral} />
      <CampoTexto rotulo="E-mail da conta" type="email" autoComplete="email" autoFocus erro={errors.email?.message} {...register("email")} />
      <Botao type="submit" carregando={isSubmitting} disabled={!hidratado} className="w-full">Enviar link</Botao>
    </form>
  );
}
