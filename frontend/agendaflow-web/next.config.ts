import type { NextConfig } from "next";

/**
 * O navegador fala só com o Next (mesma origem); /api/* é repassado para a API .NET.
 * Assim o cookie de renovação (SameSite=Strict, Path=/api/auth) funciona e não é preciso CORS.
 * Em produção, o proxy na frente faz o mesmo repasse.
 */
const urlDaApi = process.env.API_URL ?? "http://127.0.0.1:5180";

const nextConfig: NextConfig = {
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
