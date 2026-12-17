import type { NextConfig } from "next";

/**
 * O navegador fala só com o Next (mesma origem); /api/* é repassado para a API .NET.
 * Assim o cookie de renovação (SameSite=Strict, Path=/api/auth) funciona e não é preciso CORS.
 * No Docker Compose, o Caddy na frente manda /api direto para a API (com o IP real do visitante);
 * este repasse fica para o `next dev` e para o `next start` local.
 */
const urlDaApi = process.env.API_URL ?? "http://127.0.0.1:5180";

const nextConfig: NextConfig = {
  // Na imagem Docker (NEXT_STANDALONE=1) gera um servidor enxuto em .next/standalone. Fora dela fica o padrão,
  // que o `next start` usa (no CI, por exemplo).
  output: process.env.NEXT_STANDALONE === "1" ? "standalone" : undefined,
  cacheComponents: true,
  partialPrefetching: true,
  // O selo de desenvolvimento ficava sobre o botão "Sair" do menu lateral.
  devIndicators: { position: "bottom-right" },
  turbopack: {
    rules: {
      "*.css": {
        loaders: ["@tailwindcss/turbopack"],
        as: "*.css",
      },
    },
  },
  async rewrites() {
    return [{ source: "/api/:caminho*", destination: `${urlDaApi}/api/:caminho*` }];
  },
};

export default nextConfig;
