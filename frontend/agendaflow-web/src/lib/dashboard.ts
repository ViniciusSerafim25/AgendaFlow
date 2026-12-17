/** Contas de exibição do Início. Os números em si vêm prontos da API; aqui só comparação e porcentagem. */

const nomeDoMes = new Intl.DateTimeFormat("pt-BR", { month: "long", timeZone: "UTC" });

/** "2026-12" → "novembro" (o mês anterior, para "vs. novembro"). */
export function nomeDoMesAnterior(mes: string): string {
  const [ano, m] = mes.split("-").map(Number);
  return nomeDoMes.format(new Date(Date.UTC(ano, m - 2, 1)));
}

/** "2026-12", +1 → "2027-01". */
export function somarMes(mes: string, passo: number): string {
  const [ano, m] = mes.split("-").map(Number);
  const d = new Date(Date.UTC(ano, m - 1 + passo, 1));
  return `${d.getUTCFullYear()}-${String(d.getUTCMonth() + 1).padStart(2, "0")}`;
}

export type Sentido = "subiu" | "caiu" | "igual" | "sem-base";

/** Variação em relação ao mês anterior, arredondada. Com o anterior zerado não há porcentagem que faça sentido. */
export function variacao(atual: number, anterior: number): { sentido: Sentido; porcento: number | null } {
  if (anterior === 0) return { sentido: "sem-base", porcento: null };
  const porcento = Math.round(((atual - anterior) / anterior) * 100);
  return { sentido: porcento > 0 ? "subiu" : porcento < 0 ? "caiu" : "igual", porcento: Math.abs(porcento) };
}

/** Parte do todo em %, arredondada; null sem todo. */
export const porcentagem = (parte: number, todo: number): number | null => (todo === 0 ? null : Math.round((parte / todo) * 100));
