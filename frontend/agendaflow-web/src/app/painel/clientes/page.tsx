import { TelaDoPainel } from "@/components/painel/tela-do-painel";
import type { Metadata } from "next";
import { TelaClientes } from "@/components/clientes/tela-clientes";

export const metadata: Metadata = { title: "Clientes" };

export default function Clientes() {
  return (
    <TelaDoPainel>
      <TelaClientes />
    </TelaDoPainel>
  );
}
