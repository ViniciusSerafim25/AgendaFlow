import type { Metadata } from "next";
import { TelaDoPainel } from "@/components/painel/tela-do-painel";
import { SoDono } from "@/components/painel/so-dono";
import { TelaConfiguracoes } from "@/components/configuracoes/tela-configuracoes";

export const metadata: Metadata = { title: "Configurações" };

export default function Configuracoes() {
  return (
    <TelaDoPainel>
      <SoDono><TelaConfiguracoes /></SoDono>
    </TelaDoPainel>
  );
}
