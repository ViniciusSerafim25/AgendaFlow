import { TelaDoPainel } from "@/components/painel/tela-do-painel";
import type { Metadata } from "next";
import { TelaProfissionais } from "@/components/profissionais/tela-profissionais";

export const metadata: Metadata = { title: "Profissionais" };

export default function Profissionais() {
  return (
    <TelaDoPainel>
      <TelaProfissionais />
    </TelaDoPainel>
  );
}
