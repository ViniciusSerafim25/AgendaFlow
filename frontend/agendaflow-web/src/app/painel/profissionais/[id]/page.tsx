import type { Metadata } from "next";
import { DetalheProfissional } from "@/components/profissionais/detalhe-profissional";
import { TelaDoPainel } from "@/components/painel/tela-do-painel";

export const metadata: Metadata = { title: "Profissional" };

export default function Profissional() {
  // O envoltório também cobre o useParams (dado da URL) com um Suspense.
  return (
    <TelaDoPainel>
      <DetalheProfissional />
    </TelaDoPainel>
  );
}
