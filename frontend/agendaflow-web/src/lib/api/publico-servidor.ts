import { cache } from "react";
import type { PaginaPublica } from "./tipos";

const urlDaApi = process.env.API_URL ?? "http://127.0.0.1:5180";

/**
 * Só para componentes de servidor (lê API_URL, que não existe no navegador).
 * Vitrine da empresa, buscada no servidor do Next (a página chega pronta e o título aparece em links
 * compartilhados). Sem cache: um serviço alterado no painel aparece na hora. null = endereço não existe.
 * cache() do React: generateMetadata e a página fazem um pedido só.
 */
export const buscarPaginaPublica = cache(async (slug: string): Promise<PaginaPublica | null> => {
  const resposta = await fetch(`${urlDaApi}/api/publico/${encodeURIComponent(slug)}`, { cache: "no-store" });
  if (resposta.status === 404) return null;
  if (!resposta.ok) throw new Error(`A API respondeu ${resposta.status} ao buscar a página ${slug}.`);
  return resposta.json();
});
