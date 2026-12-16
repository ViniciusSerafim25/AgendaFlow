import type { Metadata } from "next";
import { FormularioRedefinir } from "@/components/conta/formulario-redefinir";

export const metadata: Metadata = { title: "Criar senha nova", referrer: "no-referrer" };

export default function RedefinirSenha() {
  return (
    <>
      <h1 className="mb-6 text-xl font-semibold">Criar senha nova</h1>
      <FormularioRedefinir />
    </>
  );
}
