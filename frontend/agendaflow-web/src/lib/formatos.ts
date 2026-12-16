/** Formatação para exibição e máscaras de digitação (pt-BR). A API recebe e devolve só dígitos/números. */

export const soDigitos = (texto: string) => texto.replace(/\D/g, "");

/** "11987654321" → "(11) 98765-4321"; "1133334444" → "(11) 3333-4444". Também serve de máscara ao digitar. */
export function formatarTelefone(valor: string): string {
  const todos = soDigitos(valor).slice(0, 13);
  const ddi = todos.length > 11 ? `+${todos.slice(0, todos.length - 11)} ` : "";
  const d = todos.slice(-11);
  if (d.length === 0) return "";
  if (d.length <= 2) return `${ddi}(${d}`;
  const resto = d.slice(2);
  const corte = resto.length === 9 ? 5 : 4; // celular: 98765-4321; fixo: 3333-4444
  const numero = resto.length > corte ? `${resto.slice(0, corte)}-${resto.slice(corte)}` : resto;
  return `${ddi}(${d.slice(0, 2)}) ${numero}`;
}

const moeda = new Intl.NumberFormat("pt-BR", { style: "currency", currency: "BRL" });

/** 45.9 → "R$ 45,90" */
export const formatarMoeda = (valor: number) => moeda.format(valor);

/**
 * Máscara de dinheiro: os dígitos entram pela direita (como numa maquininha).
 * "4590" → { texto: "45,90", valor: 45.9 }
 */
export function mascararMoeda(digitado: string): { texto: string; valor: number } {
  const centavos = Number(soDigitos(digitado).slice(0, 9) || "0");
  const valor = centavos / 100;
  return { texto: valor.toLocaleString("pt-BR", { minimumFractionDigits: 2, maximumFractionDigits: 2 }), valor };
}

/** 90 → "1h30"; 45 → "45 min"; 120 → "2h" */
export function formatarDuracao(minutos: number): string {
  if (minutos < 60) return `${minutos} min`;
  const h = Math.floor(minutos / 60);
  const m = minutos % 60;
  return m ? `${h}h${String(m).padStart(2, "0")}` : `${h}h`;
}

/** "08:00:00" → "08:00" */
export const horaCurta = (hora: string) => hora.slice(0, 5);

export const NOMES_DIAS = ["Domingo", "Segunda", "Terça", "Quarta", "Quinta", "Sexta", "Sábado"] as const;
/** Ordem de exibição: semana começando na segunda. */
export const ORDEM_DIAS = [1, 2, 3, 4, 5, 6, 0] as const;

/** Endereço da página pública a partir do nome (mesma regra do Slug da API, para a prévia). */
export function gerarSlug(nome: string): string {
  return nome
    .normalize("NFD")
    .replace(/[\u0300-\u036f]/g, "")
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, "-")
    .replace(/^-+|-+$/g, "")
    .slice(0, 60)
    .replace(/-+$/g, "");
}
