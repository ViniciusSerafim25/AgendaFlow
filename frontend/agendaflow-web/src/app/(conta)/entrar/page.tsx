import type { Metadata } from "next";
import Link from "next/link";
import { Suspense } from "react";
import { FormularioEntrar } from "@/components/conta/formulario-entrar";

export const metadata: Metadata = { title: "Entrar" };

export default function Entrar() {
  return (
    <>
      <h1 className="text-xl font-semibold">Entrar</h1>
      <p className="mb-6 mt-1 text-sm text-stone-600">Acesse o painel da sua empresa.</p>
      {/* O formulário lê ?volta= da URL: fica num Suspense para o resto da página ser pré-renderizado. */}
      <Suspense>
        <FormularioEntrar />
      </Suspense>
      <p className="mt-6 text-center text-sm text-stone-600">
        Ainda não tem conta?{" "}
        <Link href="/cadastro" className="font-medium text-marca-700 hover:underline">Criar conta</Link>
      </p>
    </>
  );
}
