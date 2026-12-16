"use client";

import { useState } from "react";
import { Controller, useForm, useWatch } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { useSalvarServico } from "@/lib/api/recursos";
import type { Servico } from "@/lib/api/tipos";
import { formatarDuracao, mascararMoeda } from "@/lib/formatos";
import { aplicarErrosDaApi } from "@/lib/formularios";
import { nome, vazioParaNull } from "@/lib/validacoes";
import { Botao } from "@/components/ui/botao";
import { AreaTexto, CampoTexto, ErroFormulario, Selecao } from "@/components/ui/campos";

/** Opções da lista: os mesmos passos que a API aceita (5 em 5 min). A API confere de novo. */
const DURACOES = [5, 10, 15, 20, 25, 30, 35, 40, 45, 50, 60, 75, 90, 105, 120, 150, 180, 210, 240, 300, 360, 420, 480];
const INTERVALOS = [0, 5, 10, 15, 20, 30, 45, 60, 90, 120];

const esquema = z.object({
  nome: nome(100),
  descricao: z.string().max(500, "Até 500 caracteres."),
  duracaoMinutos: z.number(),
  intervaloAposMinutos: z.number(),
  preco: z.number().min(0),
});
type Dados = z.infer<typeof esquema>;
const CAMPOS = ["nome", "descricao", "duracaoMinutos", "intervaloAposMinutos", "preco"] as const;

/** Mantém o valor atual na lista mesmo que não seja uma das opções padrão (ex.: 55 min). */
const comAtual = (opcoes: number[], atual: number) => (opcoes.includes(atual) ? opcoes : [...opcoes, atual].sort((a, b) => a - b));

export function FormularioServico({ servico, aoSalvar, aoCancelar }: {
  servico?: Servico;
  aoSalvar: (s: Servico) => void;
  aoCancelar: () => void;
}) {
  const salvar = useSalvarServico();
  const [erroGeral, setErroGeral] = useState<string | null>(null);
  const { register, control, handleSubmit, setError, formState: { errors, isSubmitting } } = useForm<Dados>({
    resolver: zodResolver(esquema),
    defaultValues: {
      nome: servico?.nome ?? "",
      descricao: servico?.descricao ?? "",
      duracaoMinutos: servico?.duracaoMinutos ?? 30,
      intervaloAposMinutos: servico?.intervaloAposMinutos ?? 0,
      preco: servico?.preco ?? 0,
    },
  });

  const duracao = useWatch({ control, name: "duracaoMinutos" });
  const intervalo = useWatch({ control, name: "intervaloAposMinutos" });

  const enviar = handleSubmit(async (d) => {
    setErroGeral(null);
    try {
      aoSalvar(await salvar.mutateAsync({ id: servico?.id, dados: { ...d, descricao: vazioParaNull(d.descricao) } }));
    } catch (erro) {
      setErroGeral(aplicarErrosDaApi(erro, setError, CAMPOS));
    }
  });

  return (
    <form onSubmit={enviar} noValidate className="space-y-4">
      <ErroFormulario mensagem={erroGeral} />
      <CampoTexto rotulo="Nome do serviço" autoFocus placeholder="Ex.: Corte masculino" erro={errors.nome?.message} {...register("nome")} />
      <AreaTexto rotulo="Descrição" opcional dica="Aparece para o cliente na página de agendamento." erro={errors.descricao?.message} {...register("descricao")} />
      <div className="grid gap-4 sm:grid-cols-2">
        <Selecao rotulo="Duração" erro={errors.duracaoMinutos?.message} {...register("duracaoMinutos", { valueAsNumber: true })}>
          {comAtual(DURACOES, duracao).map((m) => <option key={m} value={m}>{formatarDuracao(m)}</option>)}
        </Selecao>
        <Selecao
          rotulo="Intervalo depois"
          dica="Limpeza ou preparo. Bloqueia a agenda, mas o cliente não vê."
          erro={errors.intervaloAposMinutos?.message}
          {...register("intervaloAposMinutos", { valueAsNumber: true })}
        >
          {comAtual(INTERVALOS, intervalo).map((m) => <option key={m} value={m}>{m === 0 ? "Nenhum" : formatarDuracao(m)}</option>)}
        </Selecao>
      </div>
      <Controller
        control={control}
        name="preco"
        render={({ field }) => (
          <CampoTexto
            rotulo="Preço (R$)"
            inputMode="numeric"
            value={mascararMoeda(String(Math.round(field.value * 100))).texto}
            onChange={(e) => field.onChange(mascararMoeda(e.target.value).valor)}
            onBlur={field.onBlur}
            ref={field.ref}
            name={field.name}
            erro={errors.preco?.message}
          />
        )}
      />
      <p className="text-sm text-stone-600">
        Ocupa <span className="font-medium text-stone-800">{formatarDuracao(duracao + intervalo)}</span> na agenda do profissional.
      </p>
      <div className="flex justify-end gap-2 pt-2">
        <Botao variante="secundario" onClick={aoCancelar}>Cancelar</Botao>
        <Botao type="submit" carregando={isSubmitting}>{servico ? "Salvar alterações" : "Cadastrar serviço"}</Botao>
      </div>
    </form>
  );
}
