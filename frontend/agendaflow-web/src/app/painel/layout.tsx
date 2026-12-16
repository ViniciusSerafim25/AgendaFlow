import type { Metadata } from "next";
import { Moldura } from "@/components/painel/moldura";

export const metadata: Metadata = { title: { default: "Painel", template: "%s · AgendaFlow" }, robots: { index: false } };

/** Sempre renderiza as telas; cada uma confere a sessão (TelaDoPainel). */
export default function LayoutPainel({ children }: LayoutProps<"/painel">) {
  return <Moldura>{children}</Moldura>;
}
