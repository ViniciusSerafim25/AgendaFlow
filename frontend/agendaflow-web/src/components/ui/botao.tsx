import type { ButtonHTMLAttributes } from "react";

const variantes = {
  primario: "bg-marca-700 text-white hover:bg-marca-800 disabled:bg-marca-700/60",
  secundario: "border border-stone-300 bg-white text-stone-800 hover:bg-stone-100 disabled:text-stone-400",
  perigo: "bg-red-600 text-white hover:bg-red-700 disabled:bg-red-600/60",
  fantasma: "text-stone-700 hover:bg-stone-100 disabled:text-stone-400",
} as const;

const tamanhos = { md: "h-10 px-4 text-sm", sm: "h-8 px-3 text-sm" } as const;

export interface BotaoProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variante?: keyof typeof variantes;
  tamanho?: keyof typeof tamanhos;
  carregando?: boolean;
}

export function Botao({ variante = "primario", tamanho = "md", carregando, disabled, className = "", children, type = "button", ...resto }: BotaoProps) {
  return (
    <button
      type={type}
      disabled={disabled || carregando}
      aria-busy={carregando || undefined}
      className={`inline-flex items-center justify-center gap-2 rounded-lg font-medium transition-colors disabled:cursor-not-allowed ${variantes[variante]} ${tamanhos[tamanho]} ${className}`}
      {...resto}
    >
      {carregando && <Girando />}
      {children}
    </button>
  );
}

export function Girando({ className = "size-4" }: { className?: string }) {
  return (
    <svg className={`animate-spin ${className}`} viewBox="0 0 24 24" fill="none" aria-hidden="true">
      <circle cx="12" cy="12" r="10" stroke="currentColor" strokeWidth="3" className="opacity-25" />
      <path d="M22 12a10 10 0 0 0-10-10" stroke="currentColor" strokeWidth="3" strokeLinecap="round" />
    </svg>
  );
}
