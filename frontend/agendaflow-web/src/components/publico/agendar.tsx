"use client";

import { useRouter } from "next/navigation";
import { useId, useState, type ReactNode } from "react";
import { Controller, useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { dataPorExtenso, diasDoMes, type Data } from "@/lib/agenda";
import { ErroApi } from "@/lib/api/cliente";
import { useDiasLivres, useHorariosPublicos, useMarcarPublico } from "@/lib/api/publico";
import type { PaginaPublica } from "@/lib/api/tipos";
import { formatarDuracao, formatarMoeda } from "@/lib/formatos";
import { aplicarErrosDaApi } from "@/lib/formularios";
import { useHidratado } from "@/lib/hidratado";
import { emailOpcional, nome, telefone, vazioParaNull } from "@/lib/validacoes";
import { Botao, Girando } from "@/components/ui/botao";
import { CampoTelefone } from "@/components/ui/campo-telefone";
import { AreaTexto, CampoTexto, ErroFormulario } from "@/components/ui/campos";
import { CalendarioMes } from "./calendario-mes";

const esquema = z.object({ nome: nome(120), telefone, email: emailOpcional, observacoes: z.string().max(500, "Até 500 caracteres.") });
type Dados = z.infer<typeof esquema>;
const CAMPOS = ["nome", "telefone", "email", "observacoes"] as const;

/**
 * Agendamento pelo cliente, em passos na mesma página: serviço → profissional → dia → horário → dados.
 * Dias e horários vêm da API (a mesma regra do painel, com antecedência e janela da empresa).
 * Trocar um passo apaga as escolhas dos seguintes.
 */
export function AgendarNaEmpresa({ pagina }: { pagina: PaginaPublica }) {
  const router = useRouter();
  const hidratado = useHidratado();
  const marcar = useMarcarPublico(pagina.slug);

  const [servicoId, setServicoId] = useState(pagina.servicos.length === 1 ? pagina.servicos[0].id : "");
  const [profissionalId, setProfissionalId] = useState("");
  const [mes, setMes] = useState<Data>(pagina.primeiroDia);
  const [dia, setDia] = useState<Data | null>(null);
  const [hora, setHora] = useState<string | null>(null);
  const [erroGeral, setErroGeral] = useState<string | null>(null);
  const idHorarios = useId();
  const idDados = useId();

  const servico = pagina.servicos.find((s) => s.id === servicoId);
  const profissionais = pagina.profissionais.filter((p) => p.servicoIds.includes(servicoId));
  const profissional = profissionais.find((p) => p.id === profissionalId);

  // Pede à API só a parte do mês que está dentro da janela.
  const diasDoMesVisivel = diasDoMes(mes).filter((d) => d.startsWith(mes.slice(0, 7)));
  const de = diasDoMesVisivel[0] < pagina.primeiroDia ? pagina.primeiroDia : diasDoMesVisivel[0];
  const ate = diasDoMesVisivel.at(-1)! > pagina.ultimoDia ? pagina.ultimoDia : diasDoMesVisivel.at(-1)!;
  const dias = useDiasLivres(pagina.slug, servicoId, de, ate, profissionalId);
  const horarios = useHorariosPublicos(pagina.slug, servicoId, dia, profissionalId);
  const livres = dias.data ? new Set(dias.data.dias) : de > ate ? new Set<string>() : null;

  const { register, control, handleSubmit, setError, formState: { errors, isSubmitting } } = useForm<Dados>({
    resolver: zodResolver(esquema),
    defaultValues: { nome: "", telefone: "", email: "", observacoes: "" },
  });

  const rolarPara = (id: string) =>
    requestAnimationFrame(() => document.getElementById(id)?.scrollIntoView({ behavior: "smooth", block: "start" }));

  function escolherServico(id: string) {
    setServicoId(id);
    if (!pagina.profissionais.find((p) => p.id === profissionalId)?.servicoIds.includes(id)) setProfissionalId("");
    setDia(null);
    setHora(null);
  }

  const enviar = handleSubmit(async (d) => {
    if (!servico || !dia || !hora) return;
    setErroGeral(null);
    try {
      const { codigo } = await marcar.mutateAsync({
        servicoId: servico.id,
        profissionalId: profissionalId || null,
        inicio: `${dia}T${hora}`,
        nome: d.nome,
        telefone: d.telefone,
        email: vazioParaNull(d.email),
        observacoes: vazioParaNull(d.observacoes),
      });
      router.push(`/empresa/${pagina.slug}/agendamento/${codigo}?novo=1`);
    } catch (erro) {
      if (erro instanceof ErroApi && (erro.status === 409 || erro.status === 422)) {
        // O horário deixou de valer (alguém marcou antes, ou passou da antecedência): escolher de novo.
        setHora(null);
        setErroGeral(`${erro.detalhe ?? erro.titulo} Os horários foram atualizados.`);
        rolarPara(idHorarios);
        return;
      }
      setErroGeral(aplicarErrosDaApi(erro, setError, CAMPOS));
    }
  });

  if (pagina.servicos.length === 0) {
    return <p className="rounded-xl border border-stone-200 bg-superficie p-6 text-center text-stone-700">Esta empresa ainda não abriu horários para agendamento online.</p>;
  }

  return (
    <div className="space-y-8">
      <Passo numero={1} titulo="Escolha o serviço">
        <div className="grid gap-2">
          {pagina.servicos.map((s) => (
            <button
              key={s.id}
              type="button"
              aria-pressed={s.id === servicoId}
              onClick={() => escolherServico(s.id)}
              className={`rounded-xl border p-4 text-left transition-colors ${
                s.id === servicoId ? "border-marca-700 bg-marca-50 ring-1 ring-marca-700" : "border-stone-200 bg-superficie hover:border-stone-300"
              }`}
            >
              <span className="flex items-baseline justify-between gap-3">
                <span className="font-medium text-stone-900">{s.nome}</span>
                <span className="shrink-0 font-medium text-stone-900">{formatarMoeda(s.preco)}</span>
              </span>
              <span className="mt-0.5 block text-sm text-stone-600">{formatarDuracao(s.duracaoMinutos)}</span>
              {s.descricao && <span className="mt-1 block text-sm text-stone-500">{s.descricao}</span>}
            </button>
          ))}
        </div>
      </Passo>

      {servico && (
        <Passo numero={2} titulo="Com quem?">
          <div className="flex flex-wrap gap-2" role="group" aria-label="Profissional">
            {[{ id: "", nome: "Qualquer profissional" }, ...profissionais].map((p) => (
              <button
                key={p.id || "qualquer"}
                type="button"
                aria-pressed={p.id === profissionalId}
                onClick={() => { setProfissionalId(p.id); setDia(null); setHora(null); }}
                className={`rounded-full border px-4 py-2 text-sm font-medium ${
                  p.id === profissionalId ? "border-acao bg-acao text-white" : "border-stone-300 bg-superficie text-stone-800 hover:bg-stone-50"
                }`}
              >
                {p.nome}
              </button>
            ))}
          </div>
        </Passo>
      )}

      {servico && (
        <Passo numero={3} titulo="Escolha o dia">
          {dias.isError ? (
            <p role="alert" className="text-sm text-red-700">Não foi possível carregar os dias. Tente de novo em instantes.</p>
          ) : (
            <CalendarioMes
              mes={mes}
              primeiro={pagina.primeiroDia}
              ultimo={pagina.ultimoDia}
              livres={livres}
              escolhido={dia}
              aoMudarMes={(m) => setMes(m)}
              aoEscolher={(d) => { setDia(d); setHora(null); rolarPara(idHorarios); }}
            />
          )}
          {livres && livres.size === 0 && (
            <p className="mt-2 text-sm text-stone-600">Nenhum horário livre neste mês. Veja o próximo{profissionalId ? " ou escolha outro profissional" : ""}.</p>
          )}
        </Passo>
      )}

      {servico && dia && (
        <Passo numero={4} titulo="Escolha o horário" id={idHorarios}>
          <p className="mb-3 text-sm text-stone-600 first-letter:uppercase">{dataPorExtenso(dia)}</p>
          {horarios.isPending ? (
            <p className="flex items-center gap-2 text-sm text-stone-500"><Girando /> Procurando horários…</p>
          ) : horarios.isError ? (
            <p role="alert" className="text-sm text-red-700">Não foi possível carregar os horários.</p>
          ) : horarios.data.horarios.length === 0 ? (
            <p className="text-sm text-stone-600">Os horários deste dia acabaram. Escolha outro dia.</p>
          ) : (
            <div className="grid grid-cols-4 gap-2 sm:grid-cols-6" role="group" aria-label="Horários livres">
              {horarios.data.horarios.map((h) => (
                <button
                  key={h}
                  type="button"
                  aria-pressed={h === hora}
                  onClick={() => { setHora(h); setErroGeral(null); rolarPara(idDados); }}
                  className={`rounded-lg border py-2 text-sm font-medium tabular-nums ${
                    h === hora ? "border-acao bg-acao text-white" : "border-stone-300 bg-superficie text-stone-800 hover:border-marca-600 hover:bg-marca-50"
                  }`}
                >
                  {h}
                </button>
              ))}
            </div>
          )}
        </Passo>
      )}

      {servico && dia && hora && (
        <Passo numero={5} titulo="Seus dados" id={idDados}>
          <form method="post" onSubmit={enviar} noValidate className="space-y-4">
            <div className="rounded-xl bg-stone-100 px-4 py-3 text-sm text-stone-800">
              <span className="font-medium">{servico.nome}</span> · <span className="first-letter:uppercase">{dataPorExtenso(dia)}</span> às{" "}
              <span className="font-medium">{hora}</span> · {profissional ? `com ${profissional.nome}` : "com o profissional que estiver livre"}
            </div>
            <ErroFormulario mensagem={erroGeral} />
            <CampoTexto rotulo="Seu nome" autoComplete="name" erro={errors.nome?.message} {...register("nome")} />
            <Controller
              control={control}
              name="telefone"
              render={({ field }) => (
                <CampoTelefone rotulo="Telefone (WhatsApp)" valor={field.value} aoMudar={field.onChange} onBlur={field.onBlur} ref={field.ref}
                  name={field.name} erro={errors.telefone?.message} dica="A empresa usa para falar com você sobre o horário." />
              )}
            />
            <CampoTexto rotulo="E-mail" opcional type="email" autoComplete="email" erro={errors.email?.message} {...register("email")} />
            <AreaTexto rotulo="Observações" opcional maxLength={500} erro={errors.observacoes?.message} {...register("observacoes")} />
            <Botao type="submit" className="w-full" disabled={!hidratado} carregando={isSubmitting}>Confirmar agendamento</Botao>
            <p className="text-center text-xs text-stone-500">
              {pagina.confirmacaoAutomatica ? "O horário fica reservado na hora." : "A empresa confirma o seu horário em seguida."}
            </p>
          </form>
        </Passo>
      )}
    </div>
  );
}

function Passo({ numero, titulo, id, children }: { numero: number; titulo: string; id?: string; children: ReactNode }) {
  return (
    <section id={id} aria-label={titulo} className="scroll-mt-4">
      <h2 className="mb-3 flex items-center gap-2 text-base font-semibold text-stone-900">
        <span className="flex size-6 items-center justify-center rounded-full bg-stone-900 text-xs text-stone-50" aria-hidden="true">{numero}</span>
        {titulo}
      </h2>
      {children}
    </section>
  );
}
