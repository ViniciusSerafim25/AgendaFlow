import type { Metadata } from "next";
import { TelaDoPainel } from "@/components/painel/tela-do-painel";
import { SoDono } from "@/components/painel/so-dono";
import { TelaEquipe } from "@/components/equipe/tela-equipe";

export const metadata: Metadata = { title: "Equipe" };

export default function Equipe() {
  return (
    <TelaDoPainel>
      <SoDono><TelaEquipe /></SoDono>
    </TelaDoPainel>
  );
}
