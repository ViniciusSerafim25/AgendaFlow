import { TelaDoPainel } from "@/components/painel/tela-do-painel";
import type { Metadata } from "next";
import { TelaServicos } from "@/components/servicos/tela-servicos";

export const metadata: Metadata = { title: "Serviços" };

export default function Servicos() {
  return (
    <TelaDoPainel>
      <TelaServicos />
    </TelaDoPainel>
  );
}
