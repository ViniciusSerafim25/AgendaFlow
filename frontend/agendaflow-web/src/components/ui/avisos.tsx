"use client";

/** Avisos rápidos no canto da tela ("Cliente salvo."), lidos por leitores de tela (aria-live). */
import { createContext, use, useCallback, useMemo, useState, type ReactNode } from "react";

type Tipo = "sucesso" | "erro";
interface Aviso { id: number; tipo: Tipo; texto: string }

const Contexto = createContext<((texto: string, tipo?: Tipo) => void) | null>(null);
let proximoId = 0;

export function ProvedorAvisos({ children }: { children: ReactNode }) {
  const [avisos, setAvisos] = useState<Aviso[]>([]);

  const avisar = useCallback((texto: string, tipo: Tipo = "sucesso") => {
    const id = ++proximoId;
    setAvisos((atuais) => [...atuais.slice(-2), { id, tipo, texto }]);
    setTimeout(() => setAvisos((atuais) => atuais.filter((a) => a.id !== id)), tipo === "erro" ? 6000 : 3500);
  }, []);

  const valor = useMemo(() => avisar, [avisar]);
  return (
    <Contexto value={valor}>
      {children}
      <div aria-live="polite" className="pointer-events-none fixed inset-x-0 bottom-4 z-50 flex flex-col items-center gap-2 px-4 sm:items-end sm:pr-6">
        {avisos.map((a) => (
          <div
            key={a.id}
            role={a.tipo === "erro" ? "alert" : "status"}
            className={`pointer-events-auto rounded-lg px-4 py-2.5 text-sm font-medium shadow-lg ${
              a.tipo === "erro" ? "bg-red-600 text-white" : "bg-stone-900 text-stone-50"
            }`}
          >
            {a.texto}
          </div>
        ))}
      </div>
    </Contexto>
  );
}

export function useAvisos() {
  const avisar = use(Contexto);
  if (!avisar) throw new Error("useAvisos fora do ProvedorAvisos.");
  return avisar;
}
