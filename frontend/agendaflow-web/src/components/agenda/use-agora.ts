"use client";

import { useEffect, useState } from "react";
import { agoraNoFuso } from "@/lib/agenda";
import { useUsuario } from "@/lib/api/sessao";

/** Fuso da empresa logada (sessões antigas, sem o campo, ficam no padrão da API). */
export const useFuso = () => useUsuario().empresa.fusoHorario ?? "America/Sao_Paulo";

/** Data e minutos de agora no fuso da empresa, atualizados a cada 30 s (linha da hora atual, "hoje"). */
export function useAgora() {
  const fuso = useFuso();
  const [agora, setAgora] = useState(() => agoraNoFuso(fuso));
  useEffect(() => {
    const id = setInterval(() => setAgora(agoraNoFuso(fuso)), 30_000);
    return () => clearInterval(id);
  }, [fuso]);
  return agora;
}
