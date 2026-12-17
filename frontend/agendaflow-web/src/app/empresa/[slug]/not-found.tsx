import Link from "next/link";

export default function EmpresaNaoEncontrada() {
  return (
    <main className="mx-auto flex max-w-md flex-1 flex-col items-center justify-center px-4 py-16 text-center">
      <h1 className="text-xl font-semibold text-stone-900">Página não encontrada</h1>
      <p className="mt-2 text-sm text-stone-600">Confira o endereço que a empresa enviou para você.</p>
      <Link href="/" className="mt-6 text-sm font-medium text-marca-700 underline-offset-2 hover:underline">Ir para o AgendaFlow</Link>
    </main>
  );
}
