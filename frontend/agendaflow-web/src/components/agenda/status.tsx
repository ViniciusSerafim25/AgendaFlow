import type { StatusAgendamento } from "@/lib/api/tipos";

export const ROTULO_STATUS: Record<StatusAgendamento, string> = {
  Pendente: "Pendente",
  Confirmado: "Confirmado",
  Concluido: "Concluído",
  Cancelado: "Cancelado",
  NaoCompareceu: "Faltou",
};

/** Cores do cartão na grade (fundo, borda à esquerda e texto). */
export const COR_STATUS: Record<StatusAgendamento, string> = {
  Pendente: "bg-amber-50 border-amber-500 text-amber-950",
  Confirmado: "bg-marca-50 border-marca-600 text-marca-900",
  Concluido: "bg-emerald-50 border-emerald-600 text-emerald-950",
  Cancelado: "bg-stone-50 border-stone-300 text-stone-500 line-through",
  NaoCompareceu: "bg-rose-50 border-rose-500 text-rose-950",
};

const COR_SELO: Record<StatusAgendamento, string> = {
  Pendente: "bg-amber-50 text-amber-800 ring-amber-200",
  Confirmado: "bg-marca-50 text-marca-800 ring-marca-200",
  Concluido: "bg-emerald-50 text-emerald-800 ring-emerald-200",
  Cancelado: "bg-stone-100 text-stone-600 ring-stone-200",
  NaoCompareceu: "bg-rose-50 text-rose-800 ring-rose-200",
};

export function SeloStatus({ status }: { status: StatusAgendamento }) {
  return (
    <span className={`inline-flex items-center rounded-full px-2 py-0.5 text-xs font-medium ring-1 ${COR_SELO[status]}`}>
      {ROTULO_STATUS[status]}
    </span>
  );
}

/** Ainda pode ser remarcado ou cancelado. */
export const emAberto = (status: StatusAgendamento) => status === "Pendente" || status === "Confirmado";
