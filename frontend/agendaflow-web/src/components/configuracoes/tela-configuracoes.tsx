"use client";

import { useId, useState, type ReactNode } from "react";
import { Controller, useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { ErroApi } from "@/lib/api/cliente";
import { useConfiguracoes, useSalvarConfiguracoes } from "@/lib/api/recursos";
import { useSessao } from "@/lib/api/sessao";
import type { Configuracoes } from "@/lib/api/tipos";
import { aplicarErrosDaApi } from "@/lib/formularios";
import { emailOpcional, nome, telefoneOpcional, vazioParaNull } from "@/lib/validacoes";
import { useAvisos } from "@/components/ui/avisos";
import { Botao } from "@/components/ui/botao";
import { CampoTexto, ErroFormulario, Selecao } from "@/components/ui/campos";
import { CampoTelefone } from "@/components/ui/campo-telefone";
import { CabecalhoPagina, Carregando, Cartao, ErroAoCarregar } from "@/components/ui/estados";

const ANTECEDENCIAS = [0, 15, 30, 60, 120, 180, 240, 360, 720, 1440, 2880, 4320, 10080];
const JANELAS = [7, 14, 15, 30, 45, 60, 90, 120, 180, 365];

/** 0 → "Nenhuma"; 90 → "1 h 30 min"; 1440 → "1 dia". */
export function rotuloAntecedencia(minutos: number): string {
  if (minutos === 0) return "Nenhuma (até a hora do horário)";
  if (minutos % 1440 === 0) return minutos === 1440 ? "1 dia" : `${minutos / 1440} dias`;
  const h = Math.floor(minutos / 60);
  const m = minutos % 60;
  return [h && `${h} h`, m && `${m} min`].filter(Boolean).join(" ");
}

/** "America/Sao_Paulo" → "Horário de Brasília". */
const nomeDoFuso = (fuso: string) =>
  new Intl.DateTimeFormat("pt-BR", { timeZone: fuso, timeZoneName: "longGeneric" }).formatToParts(new Date())
    .find((p) => p.type === "timeZoneName")?.value ?? fuso;

const comAtual = (opcoes: number[], atual: number) => (opcoes.includes(atual) ? opcoes : [...opcoes, atual].sort((a, b) => a - b));

const esquema = z.object({
  nome: nome(120),
  telefone: telefoneOpcional,
  email: emailOpcional,
  endereco: z.string().max(300, "Até 300 caracteres."),
  confirmacaoAutomatica: z.boolean(),
  antecedenciaMinimaMinutos: z.number(),
  janelaMaximaDias: z.number(),
});
type Dados = z.infer<typeof esquema>;
const CAMPOS = ["nome", "telefone", "email", "endereco", "antecedenciaMinimaMinutos", "janelaMaximaDias"] as const;

export function TelaConfiguracoes() {
  const consulta = useConfiguracoes();
  return (
    <>
      <CabecalhoPagina titulo="Configurações" descricao="Dados da empresa e como funciona o agendamento pela sua página." />
      {consulta.isPending ? (
        <Cartao><Carregando linhas={6} /></Cartao>
      ) : consulta.isError ? (
        <Cartao><ErroAoCarregar erro={consulta.error} tentarDeNovo={() => void consulta.refetch()} /></Cartao>
      ) : (
        // A versão muda a cada gravação: o formulário recomeça com o que ficou salvo.
        <Formulario key={consulta.data.versao} config={consulta.data} recarregar={() => void consulta.refetch()} />
      )}
    </>
  );
}

function Formulario({ config, recarregar }: { config: Configuracoes; recarregar: () => void }) {
  const salvar = useSalvarConfiguracoes();
  const { renomearEmpresa } = useSessao();
  const avisar = useAvisos();
  const [erroGeral, setErroGeral] = useState<string | null>(null);
  const [desatualizado, setDesatualizado] = useState(false);
  const { register, control, handleSubmit, setError, formState: { errors, isSubmitting, isDirty } } = useForm<Dados>({
    resolver: zodResolver(esquema),
    defaultValues: {
      nome: config.nome,
      telefone: config.telefone ?? "",
      email: config.email ?? "",
      endereco: config.endereco ?? "",
      confirmacaoAutomatica: config.confirmacaoAutomatica,
      antecedenciaMinimaMinutos: config.antecedenciaMinimaMinutos,
      janelaMaximaDias: config.janelaMaximaDias,
    },
  });

  const enviar = handleSubmit(async (d) => {
    setErroGeral(null);
    try {
      const salvas = await salvar.mutateAsync({
        ...d,
        telefone: vazioParaNull(d.telefone),
        email: vazioParaNull(d.email),
        endereco: vazioParaNull(d.endereco),
        versao: config.versao,
      });
      renomearEmpresa(salvas.nome);
      avisar("Configurações salvas.");
    } catch (erro) {
      setDesatualizado(erro instanceof ErroApi && erro.status === 409);
      setErroGeral(aplicarErrosDaApi(erro, setError, CAMPOS));
    }
  });

  const pagina = `${window.location.origin}/empresa/${config.slug}`; // o painel só renderiza no navegador

  return (
    <form onSubmit={enviar} noValidate className="space-y-6">
      <ErroFormulario mensagem={erroGeral}>
        {desatualizado && (
          <> <button type="button" onClick={recarregar} className="font-medium underline">Recarregar</button> (as mudanças desta tela serão perdidas)</>
        )}
      </ErroFormulario>

      <Bloco titulo="Dados da empresa" descricao="Aparecem no topo da sua página de agendamento.">
        <CampoTexto rotulo="Nome da empresa" erro={errors.nome?.message} {...register("nome")} />
        <div className="grid gap-4 sm:grid-cols-2">
          <Controller
            control={control}
            name="telefone"
            render={({ field }) => (
              <CampoTelefone rotulo="Telefone" opcional valor={field.value} aoMudar={field.onChange} onBlur={field.onBlur}
                ref={field.ref} name={field.name} erro={errors.telefone?.message} />
            )}
          />
          <CampoTexto rotulo="E-mail de contato" opcional type="email" autoComplete="email" erro={errors.email?.message} {...register("email")} />
        </div>
        <CampoTexto rotulo="Endereço" opcional placeholder="Rua, número, bairro, cidade" erro={errors.endereco?.message} {...register("endereco")} />
      </Bloco>

      <Bloco titulo="Agendamento online" descricao="Regras para quem marca pela sua página. No painel, a equipe marca sem essas restrições.">
        <Caixa
          rotulo="Confirmar os pedidos automaticamente"
          dica="Ligado: o pedido já entra confirmado. Desligado: entra como pendente e aparece no Início para alguém da equipe confirmar. O horário fica reservado nos dois casos."
          {...register("confirmacaoAutomatica")}
        />
        <div className="grid gap-4 sm:grid-cols-2">
          <Selecao
            rotulo="Antecedência mínima"
            dica="Quanto tempo antes do horário o cliente ainda pode marcar ou cancelar pela internet."
            erro={errors.antecedenciaMinimaMinutos?.message}
            {...register("antecedenciaMinimaMinutos", { valueAsNumber: true })}
          >
            {comAtual(ANTECEDENCIAS, config.antecedenciaMinimaMinutos).map((m) => <option key={m} value={m}>{rotuloAntecedencia(m)}</option>)}
          </Selecao>
          <Selecao
            rotulo="Mostrar horários até"
            dica="Até quantos dias à frente a página oferece horários."
            erro={errors.janelaMaximaDias?.message}
            {...register("janelaMaximaDias", { valueAsNumber: true })}
          >
            {comAtual(JANELAS, config.janelaMaximaDias).map((d) => <option key={d} value={d}>{d} dias</option>)}
          </Selecao>
        </div>
      </Bloco>

      <Bloco titulo="Endereço e fuso horário" descricao="Ficam fixos: trocar quebraria os links já enviados aos clientes e mudaria os horários já marcados. Para trocar, fale com o suporte.">
        <dl className="grid gap-4 text-sm sm:grid-cols-2">
          <div>
            <dt className="font-medium text-stone-800">Página de agendamento</dt>
            <dd className="mt-1 break-all text-stone-600">{pagina}</dd>
          </div>
          <div>
            <dt className="font-medium text-stone-800">Fuso horário</dt>
            <dd className="mt-1 text-stone-600">{nomeDoFuso(config.fusoHorario)} ({config.fusoHorario})</dd>
          </div>
        </dl>
      </Bloco>

      <div className="flex justify-end">
        <Botao type="submit" carregando={isSubmitting} disabled={!isDirty}>Salvar configurações</Botao>
      </div>
    </form>
  );
}

function Bloco({ titulo, descricao, children }: { titulo: string; descricao: string; children: ReactNode }) {
  const id = useId();
  return (
    <section aria-labelledby={id}>
      <Cartao className="p-4 sm:p-6">
        <h2 id={id} className="font-semibold text-stone-900">{titulo}</h2>
        <p className="mt-1 text-sm text-stone-600">{descricao}</p>
        <div className="mt-4 space-y-4">{children}</div>
      </Cartao>
    </section>
  );
}

function Caixa({ rotulo, dica, ...resto }: { rotulo: string; dica: string } & React.InputHTMLAttributes<HTMLInputElement> & { ref?: React.Ref<HTMLInputElement> }) {
  const id = useId();
  return (
    <div className="flex gap-3">
      <input id={id} type="checkbox" aria-describedby={`${id}-dica`} className="mt-0.5 size-4 shrink-0 accent-marca-700" {...resto} />
      <div>
        <label htmlFor={id} className="text-sm font-medium text-stone-800">{rotulo}</label>
        <p id={`${id}-dica`} className="text-sm text-stone-500">{dica}</p>
      </div>
    </div>
  );
}
