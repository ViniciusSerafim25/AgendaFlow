import type { Metadata } from "next";
import Link from "next/link";
import { FormularioEsqueci } from "@/components/conta/formulario-esqueci";

export const metadata: Metadata = { title: "Esqueci a senha" };

export default function EsqueciSenha() {
  return (
    <>
      <h1 className="text-xl font-semibold">Esqueci a senha</h1>
      <p className="mb-6 mt-1 text-sm text-stone-600">Enviamos um link para você criar uma senha nova.</p>
      <FormularioEsqueci />
      <p className="mt-6 text-center text-sm">
        <Link href="/entrar" className="font-medium text-marca-700 hover:underline">Voltar para entrar</Link>
      </p>
    </>
  );
}
