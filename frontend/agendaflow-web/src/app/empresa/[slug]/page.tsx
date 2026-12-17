import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { Suspense } from "react";
import { buscarPaginaPublica } from "@/lib/api/publico-servidor";
import { AgendarNaEmpresa } from "@/components/publico/agendar";
import { CarregandoPublico, MolduraPublica } from "@/components/publico/moldura-publica";

export async function generateMetadata({ params }: PageProps<"/empresa/[slug]">): Promise<Metadata> {
  const pagina = await buscarPaginaPublica((await params).slug);
  if (!pagina) return { title: "Página não encontrada" };
  return {
    title: { absolute: `Agendar em ${pagina.nome}` },
    description: `Agende online em ${pagina.nome}: ${pagina.servicos.slice(0, 5).map((s) => s.nome).join(", ")}.`,
  };
}

/** Página pública: vitrine renderizada no servidor; dias e horários são buscados no navegador. */
export default function PaginaDaEmpresa({ params }: PageProps<"/empresa/[slug]">) {
  return (
    <Suspense fallback={<CarregandoPublico />}>
      {params.then(({ slug }) => <Vitrine slug={slug} />)}
    </Suspense>
  );
}

async function Vitrine({ slug }: { slug: string }) {
  const pagina = await buscarPaginaPublica(slug);
  if (!pagina) notFound();
  return (
    <MolduraPublica pagina={pagina}>
      <AgendarNaEmpresa pagina={pagina} />
    </MolduraPublica>
  );
}
