import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { Suspense } from "react";
import { buscarPaginaPublica } from "@/lib/api/publico-servidor";
import { LinkDoCliente } from "@/components/publico/link-do-cliente";
import { CarregandoPublico, MolduraPublica } from "@/components/publico/moldura-publica";

// Link pessoal: fora dos buscadores.
export const metadata: Metadata = { title: "Seu agendamento", robots: { index: false, follow: false } };

/** O agendamento do cliente, pelo link secreto. Os dados dele são buscados só no navegador. */
export default function AgendamentoDoCliente({ params }: PageProps<"/empresa/[slug]/agendamento/[codigo]">) {
  return (
    <Suspense fallback={<CarregandoPublico />}>
      {params.then(({ slug, codigo }) => <Conteudo slug={slug} codigo={codigo} />)}
    </Suspense>
  );
}

async function Conteudo({ slug, codigo }: { slug: string; codigo: string }) {
  const pagina = await buscarPaginaPublica(slug);
  if (!pagina) notFound();
  return (
    <MolduraPublica pagina={pagina}>
      <LinkDoCliente slug={pagina.slug} codigo={codigo} />
    </MolduraPublica>
  );
}
