"use client";

/**
 * Campos de formulário com rótulo, dica e erro ligados por aria-describedby.
 * Os ids vêm de useId: páginas escondidas pela navegação continuam no DOM, e ids fixos colidiriam.
 */
import { useId, type InputHTMLAttributes, type ReactNode, type Ref, type SelectHTMLAttributes, type TextareaHTMLAttributes } from "react";

interface Comum {
  rotulo: string;
  erro?: string;
  dica?: ReactNode;
  opcional?: boolean;
}

const estiloCampo = (erro?: string) =>
  `block w-full rounded-lg border bg-superficie px-3 text-sm text-stone-900 placeholder:text-stone-400 disabled:bg-stone-100 ${
    erro ? "border-red-500 focus-visible:outline-red-600" : "border-stone-300"
  }`;

function Moldura({ id, rotulo, erro, dica, opcional, children }: Comum & { id: string; children: ReactNode }) {
  return (
    <div className="space-y-1.5">
      <label htmlFor={id} className="block text-sm font-medium text-stone-800">
        {rotulo}
        {opcional && <span className="ml-1 font-normal text-stone-500">(opcional)</span>}
      </label>
      {children}
      {erro ? (
        <p id={`${id}-erro`} className="text-sm text-red-700">{erro}</p>
      ) : dica ? (
        <p id={`${id}-dica`} className="text-sm text-stone-500">{dica}</p>
      ) : null}
    </div>
  );
}

const descricao = (id: string, erro?: string, dica?: ReactNode) =>
  erro ? `${id}-erro` : dica ? `${id}-dica` : undefined;

export function CampoTexto({ rotulo, erro, dica, opcional, className = "", ref, ...resto }:
  Comum & InputHTMLAttributes<HTMLInputElement> & { ref?: Ref<HTMLInputElement> }) {
  const id = useId();
  return (
    <Moldura id={id} rotulo={rotulo} erro={erro} dica={dica} opcional={opcional}>
      <input
        id={id}
        ref={ref}
        aria-invalid={erro ? true : undefined}
        aria-describedby={descricao(id, erro, dica)}
        className={`h-10 ${estiloCampo(erro)} ${className}`}
        {...resto}
      />
    </Moldura>
  );
}

export function AreaTexto({ rotulo, erro, dica, opcional, className = "", ref, ...resto }:
  Comum & TextareaHTMLAttributes<HTMLTextAreaElement> & { ref?: Ref<HTMLTextAreaElement> }) {
  const id = useId();
  return (
    <Moldura id={id} rotulo={rotulo} erro={erro} dica={dica} opcional={opcional}>
      <textarea
        id={id}
        ref={ref}
        rows={3}
        aria-invalid={erro ? true : undefined}
        aria-describedby={descricao(id, erro, dica)}
        className={`py-2 ${estiloCampo(erro)} ${className}`}
        {...resto}
      />
    </Moldura>
  );
}

export function Selecao({ rotulo, erro, dica, opcional, className = "", ref, children, ...resto }:
  Comum & SelectHTMLAttributes<HTMLSelectElement> & { ref?: Ref<HTMLSelectElement> }) {
  const id = useId();
  return (
    <Moldura id={id} rotulo={rotulo} erro={erro} dica={dica} opcional={opcional}>
      <select
        id={id}
        ref={ref}
        aria-invalid={erro ? true : undefined}
        aria-describedby={descricao(id, erro, dica)}
        className={`h-10 ${estiloCampo(erro)} ${className}`}
        {...resto}
      >
        {children}
      </select>
    </Moldura>
  );
}

/** Mensagem geral do formulário (regra de negócio, conflito, sem conexão). */
export function ErroFormulario({ mensagem, children }: { mensagem: string | null; children?: ReactNode }) {
  if (!mensagem) return null;
  return (
    <div role="alert" className="rounded-lg border border-red-200 bg-red-50 px-3 py-2 text-sm text-red-800">
      {mensagem}
      {children}
    </div>
  );
}
