import type { Metadata } from "next";
import { Inter } from "next/font/google";
import { Provedores } from "./provedores";
import "./globals.css";

const inter = Inter({ variable: "--font-inter", subsets: ["latin"] });

export const metadata: Metadata = {
  title: { default: "AgendaFlow", template: "%s · AgendaFlow" },
  description: "Agendamentos online para clínicas, salões, barbearias e consultórios.",
};

export default function RootLayout({ children }: LayoutProps<"/">) {
  return (
    <html lang="pt-BR" className={`${inter.variable} h-full`}>
      <body className="flex min-h-full flex-col font-sans">
        <Provedores>{children}</Provedores>
      </body>
    </html>
  );
}
