import type { Metadata } from "next";
import { TelaDoPainel } from "@/components/painel/tela-do-painel";
import { TelaMinhaConta } from "@/components/conta/tela-minha-conta";

export const metadata: Metadata = { title: "Minha conta" };

export default function MinhaConta() {
  return (
    <TelaDoPainel>
      <TelaMinhaConta />
    </TelaDoPainel>
  );
}
