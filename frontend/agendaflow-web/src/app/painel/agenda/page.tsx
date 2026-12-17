import type { Metadata } from "next";
import { TelaAgenda } from "@/components/agenda/tela-agenda";
import { TelaDoPainel } from "@/components/painel/tela-do-painel";

export const metadata: Metadata = { title: "Agenda" };

export default function Agenda() {
  // O envoltório também cobre o useSearchParams (visão e data ficam no endereço) com um Suspense.
  return (
    <TelaDoPainel>
      <TelaAgenda />
    </TelaDoPainel>
  );
}
