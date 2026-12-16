import type { Metadata } from "next";
import Link from "next/link";
import { FormularioCadastro } from "@/components/conta/formulario-cadastro";

export const metadata: Metadata = { title: "Criar conta" };

export default function Cadastro() {
  return (
    <>
      <h1 className="text-xl font-semibold">Criar conta</h1>
      <p className="mb-6 mt-1 text-sm text-stone-600">Cadastre sua empresa. Você será o dono da conta.</p>
      <FormularioCadastro />
      <p className="mt-6 text-center text-sm text-stone-600">
        Já tem conta? <Link href="/entrar" className="font-medium text-marca-700 hover:underline">Entrar</Link>
      </p>
    </>
  );
}
