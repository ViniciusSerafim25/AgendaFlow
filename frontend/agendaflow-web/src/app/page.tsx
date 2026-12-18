import Link from "next/link";
import { Marca } from "@/components/marca";
import { BotaoTema } from "@/components/ui/tema";

export default function Inicio() {
  return (
    <div className="flex flex-1 flex-col">
      <header className="mx-auto flex w-full max-w-6xl items-center justify-between px-6 py-5">
        <Marca />
        <nav className="flex items-center gap-2 text-sm">
          <BotaoTema />
          <Link href="/entrar" className="rounded-lg px-3 py-2 font-medium text-stone-700 hover:bg-stone-100">Entrar</Link>
          <Link href="/cadastro" className="rounded-lg bg-acao px-3 py-2 font-medium text-white hover:bg-acao-hover">Criar conta</Link>
        </nav>
      </header>

      <main className="mx-auto flex w-full max-w-6xl flex-1 flex-col justify-center px-6 pb-24">
        <p className="text-sm font-semibold uppercase tracking-wider text-marca-700">Agenda online</p>
        <h1 className="mt-3 max-w-3xl text-4xl font-semibold tracking-tight text-stone-900 sm:text-5xl">
          Seus clientes marcam sozinhos. Sua agenda nunca tem conflito.
        </h1>
        <p className="mt-5 max-w-2xl text-lg text-stone-600">
          Serviços, profissionais, horários e clientes num só lugar, com uma página pública de agendamento
          para clínicas, salões, barbearias e consultórios.
        </p>
        <div className="mt-8 flex flex-wrap gap-3">
          <Link href="/cadastro" className="rounded-lg bg-acao px-5 py-3 font-medium text-white hover:bg-acao-hover">Começar grátis</Link>
          <Link href="/entrar" className="rounded-lg border border-stone-300 bg-superficie px-5 py-3 font-medium text-stone-800 hover:bg-stone-100">Já tenho conta</Link>
        </div>
      </main>
    </div>
  );
}
