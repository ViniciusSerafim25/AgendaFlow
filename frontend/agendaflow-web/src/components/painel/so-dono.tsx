"use client";

import Link from "next/link";
import type { ReactNode } from "react";
import { useUsuario } from "@/lib/api/sessao";
import { Cartao, Vazio } from "@/components/ui/estados";

/** Telas do dono (equipe, configurações). A API recusa a recepção; aqui só evita uma tela de erro. */
export function SoDono({ children }: { children: ReactNode }) {
  if (useUsuario().papel === "Dono") return children;
  return (
    <Cartao>
      <Vazio titulo="Só o dono da empresa acessa esta tela.">
        <Link href="/painel" className="font-medium text-marca-700 hover:underline">Voltar para o início</Link>
      </Vazio>
    </Cartao>
  );
}
