"use client";

import { useState } from "react";
import { Controller, useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { ErroApi } from "@/lib/api/cliente";
import { useSalvarCliente } from "@/lib/api/recursos";
import type { Cliente } from "@/lib/api/tipos";
import { formatarTelefone } from "@/lib/formatos";
import { aplicarErrosDaApi } from "@/lib/formularios";
import { emailOpcional, nome, telefone, vazioParaNull } from "@/lib/validacoes";
import { Botao } from "@/components/ui/botao";
import { CampoTelefone } from "@/components/ui/campo-telefone";
import { AreaTexto, CampoTexto, ErroFormulario } from "@/components/ui/campos";

const esquema = z.object({ nome: nome(120), telefone, email: emailOpcional, observacoes: z.string().max(1000, "Até 1000 caracteres.") });
type Dados = z.infer<typeof esquema>;
const CAMPOS = ["nome", "telefone", "email", "observacoes"] as const;

export function FormularioCliente({ cliente, aoSalvar, aoCancelar, aoAbrirExistente }: {
  cliente?: Cliente;
  aoSalvar: (c: Cliente) => void;
  aoCancelar: () => void;
  /** Telefone já usado por outro cliente: oferece abrir o cadastro dele. */
  aoAbrirExistente: (id: string) => void;
}) {
  const salvar = useSalvarCliente();
  const [erroGeral, setErroGeral] = useState<string | null>(null);
  const [existente, setExistente] = useState<string | null>(null);
  const { register, control, handleSubmit, setError, formState: { errors, isSubmitting } } = useForm<Dados>({
    resolver: zodResolver(esquema),
    defaultValues: {
      nome: cliente?.nome ?? "",
      telefone: cliente ? formatarTelefone(cliente.telefone) : "",
      email: cliente?.email ?? "",
      observacoes: cliente?.observacoes ?? "",
    },
  });

  const enviar = handleSubmit(async (d) => {
    setErroGeral(null);
    setExistente(null);
    try {
      const salvo = await salvar.mutateAsync({
        id: cliente?.id,
        dados: { nome: d.nome, telefone: d.telefone, email: vazioParaNull(d.email), observacoes: vazioParaNull(d.observacoes) },
      });
      aoSalvar(salvo);
    } catch (erro) {
      if (erro instanceof ErroApi && erro.status === 409 && typeof erro.extras.clienteId === "string") {
        setExistente(erro.extras.clienteId);
        setError("telefone", { type: "servidor", message: erro.detalhe }, { shouldFocus: true });
        return;
      }
      setErroGeral(aplicarErrosDaApi(erro, setError, CAMPOS));
    }
  });

  return (
    <form onSubmit={enviar} noValidate className="space-y-4">
      <ErroFormulario mensagem={erroGeral} />
      <CampoTexto rotulo="Nome" autoFocus autoComplete="off" erro={errors.nome?.message} {...register("nome")} />
      <Controller
        control={control}
        name="telefone"
        render={({ field }) => (
          <CampoTelefone
            rotulo="Telefone (WhatsApp)"
            valor={field.value}
            aoMudar={field.onChange}
            onBlur={field.onBlur}
            ref={field.ref}
            name={field.name}
            erro={errors.telefone?.message}
          />
        )}
      />
      {existente && (
        <button type="button" onClick={() => aoAbrirExistente(existente)} className="-mt-2 text-sm font-medium text-marca-700 hover:underline">
          Abrir o cadastro desse cliente
        </button>
      )}
      <CampoTexto rotulo="E-mail" type="email" opcional autoComplete="off" erro={errors.email?.message} {...register("email")} />
      <AreaTexto rotulo="Observações" opcional dica="Preferências, alergias, histórico…" erro={errors.observacoes?.message} {...register("observacoes")} />
      <div className="flex justify-end gap-2 pt-2">
        <Botao variante="secundario" onClick={aoCancelar}>Cancelar</Botao>
        <Botao type="submit" carregando={isSubmitting}>{cliente ? "Salvar alterações" : "Cadastrar cliente"}</Botao>
      </div>
    </form>
  );
}
