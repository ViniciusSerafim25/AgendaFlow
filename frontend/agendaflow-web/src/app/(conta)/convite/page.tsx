import type { Metadata } from "next";
import { FormularioConvite } from "@/components/conta/formulario-convite";

export const metadata: Metadata = { title: "Aceitar convite", referrer: "no-referrer", robots: { index: false } };

export default function AceitarConvite() {
  return (
    <>
      <h1 className="mb-2 text-xl font-semibold">Boas-vindas à equipe</h1>
      <p className="mb-6 text-sm text-stone-600">Crie sua senha para entrar na agenda.</p>
      <FormularioConvite />
    </>
  );
}
