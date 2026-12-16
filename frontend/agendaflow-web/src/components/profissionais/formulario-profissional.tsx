"use client";

import { useState } from "react";
import { Controller, useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { useSalvarProfissional } from "@/lib/api/recursos";
import type { ProfissionalDetalhe, ProfissionalResumo } from "@/lib/api/tipos";
import { formatarTelefone } from "@/lib/formatos";
import { aplicarErrosDaApi } from "@/lib/formularios";
import { emailOpcional, nome, telefoneOpcional, vazioParaNull } from "@/lib/validacoes";
import { Botao } from "@/components/ui/botao";
import { CampoTelefone } from "@/components/ui/campo-telefone";
import { CampoTexto, ErroFormulario } from "@/components/ui/campos";

const esquema = z.object({ nome: nome(120), email: emailOpcional, telefone: telefoneOpcional });
type Dados = z.infer<typeof esquema>;
const CAMPOS = ["nome", "email", "telefone"] as const;

export function FormularioProfissional({ profissional, aoSalvar, aoCancelar, rotuloSalvar }: {
  profissional?: ProfissionalResumo;
  aoSalvar: (p: ProfissionalDetalhe) => void;
  aoCancelar?: () => void;
  rotuloSalvar?: string;
}) {
  const salvar = useSalvarProfissional();
  const [erroGeral, setErroGeral] = useState<string | null>(null);
  const { register, control, handleSubmit, setError, reset, formState: { errors, isSubmitting, isDirty } } = useForm<Dados>({
    resolver: zodResolver(esquema),
    defaultValues: {
      nome: profissional?.nome ?? "",
      email: profissional?.email ?? "",
      telefone: profissional?.telefone ? formatarTelefone(profissional.telefone) : "",
    },
  });

  const enviar = handleSubmit(async (d) => {
    setErroGeral(null);
    try {
      const salvo = await salvar.mutateAsync({
        id: profissional?.id,
        dados: { nome: d.nome, email: vazioParaNull(d.email), telefone: vazioParaNull(d.telefone) },
      });
      reset(d); // o formulário volta a "sem alterações"
      aoSalvar(salvo);
    } catch (erro) {
      setErroGeral(aplicarErrosDaApi(erro, setError, CAMPOS));
    }
  });

  return (
    <form onSubmit={enviar} noValidate className="space-y-4">
      <ErroFormulario mensagem={erroGeral} />
      <CampoTexto rotulo="Nome" autoFocus={!profissional} autoComplete="off" erro={errors.nome?.message} {...register("nome")} />
      <div className="grid gap-4 sm:grid-cols-2">
        <CampoTexto rotulo="E-mail" type="email" opcional autoComplete="off" erro={errors.email?.message} {...register("email")} />
        <Controller
          control={control}
          name="telefone"
          render={({ field }) => (
            <CampoTelefone rotulo="Telefone" opcional valor={field.value} aoMudar={field.onChange} onBlur={field.onBlur} ref={field.ref} name={field.name} erro={errors.telefone?.message} />
          )}
        />
      </div>
      <div className="flex justify-end gap-2 pt-2">
        {aoCancelar && <Botao variante="secundario" onClick={aoCancelar}>Cancelar</Botao>}
        <Botao type="submit" carregando={isSubmitting} disabled={!!profissional && !isDirty}>
          {rotuloSalvar ?? (profissional ? "Salvar dados" : "Cadastrar profissional")}
        </Botao>
      </div>
    </form>
  );
}
