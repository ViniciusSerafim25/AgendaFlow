import { Marca } from "@/components/marca";

/** Telas de conta: um cartão centralizado. */
export default function LayoutConta({ children }: LayoutProps<"/">) {
  return (
    <main className="flex flex-1 flex-col items-center justify-center px-4 py-12">
      <Marca className="mb-8 text-lg" />
      <div className="w-full max-w-md rounded-2xl border border-stone-200 bg-white p-6 shadow-sm sm:p-8">{children}</div>
    </main>
  );
}
