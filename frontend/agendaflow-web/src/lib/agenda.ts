/**
 * Contas da agenda sobre datas em texto, no fuso da empresa.
 *
 * A API fala em horário local da empresa ("2026-12-21T14:30:00"). Aqui esses textos nunca passam pelo fuso do
 * navegador: um computador em outro fuso mostra os mesmos horários. O `Date` só aparece em UTC, como calculadora
 * de calendário (somar dias, dia da semana), e para descobrir "agora" no fuso da empresa (Intl).
 */
import type { DiaSemana, FaixaHorario } from "./api/tipos";

/** "2026-12-21" */
export type Data = string;
export type Visao = "dia" | "semana" | "mes";

const DIA_MS = 86_400_000;

const paraUtc = (data: Data) => Date.UTC(Number(data.slice(0, 4)), Number(data.slice(5, 7)) - 1, Number(data.slice(8, 10)));
const deUtc = (ms: number): Data => new Date(ms).toISOString().slice(0, 10);

export const ehData = (texto: string | null | undefined): texto is Data =>
  !!texto && /^\d{4}-\d{2}-\d{2}$/.test(texto) && deUtc(paraUtc(texto)) === texto;

export const somarDias = (data: Data, dias: number): Data => deUtc(paraUtc(data) + dias * DIA_MS);

/** 0 = domingo … 6 = sábado, como na grade da API. */
export const diaDaSemana = (data: Data) => new Date(paraUtc(data)).getUTCDay() as DiaSemana;

/** A semana começa na segunda, como no editor da grade. */
export const inicioDaSemana = (data: Data): Data => somarDias(data, -((diaDaSemana(data) + 6) % 7));

export const diasDaSemana = (data: Data): Data[] => {
  const segunda = inicioDaSemana(data);
  return Array.from({ length: 7 }, (_, i) => somarDias(segunda, i));
};

/** Semanas inteiras (segunda a domingo) que cobrem o mês da data: 4 a 6 linhas de 7 dias. */
export function diasDoMes(data: Data): Data[] {
  const primeiro = `${data.slice(0, 7)}-01`;
  const ultimo = somarDias(somarMeses(primeiro, 1), -1);
  const dias: Data[] = [];
  for (let d = inicioDaSemana(primeiro); d <= ultimo || dias.length % 7 !== 0; d = somarDias(d, 1)) dias.push(d);
  return dias;
}

/** Soma meses mantendo o dia, ou o último dia do mês se ele não existir (31/jan + 1 mês = 28 ou 29/fev). */
export function somarMeses(data: Data, meses: number): Data {
  const total = Number(data.slice(0, 4)) * 12 + Number(data.slice(5, 7)) - 1 + meses;
  const ano = Math.floor(total / 12);
  const mes = total % 12;
  const diasNoMes = new Date(Date.UTC(ano, mes + 1, 0)).getUTCDate();
  return deUtc(Date.UTC(ano, mes, Math.min(Number(data.slice(8, 10)), diasNoMes)));
}

/** Primeiro e último dia que a visão mostra (para pedir os agendamentos à API). */
export function periodoDaVisao(visao: Visao, data: Data): { de: Data; ate: Data } {
  if (visao === "dia") return { de: data, ate: data };
  const dias = visao === "semana" ? diasDaSemana(data) : diasDoMes(data);
  return { de: dias[0], ate: dias.at(-1)! };
}

export const navegar = (visao: Visao, data: Data, passo: 1 | -1): Data =>
  visao === "dia" ? somarDias(data, passo) : visao === "semana" ? somarDias(data, 7 * passo) : somarMeses(data, passo);

// ---------------- Horas ----------------

/** "14:30", "14:30:00" ou "2026-12-21T14:30:00" → minutos desde a meia-noite (870). */
export function minutosDe(texto: string): number {
  const hora = texto.includes("T") ? texto.slice(11) : texto;
  return Number(hora.slice(0, 2)) * 60 + Number(hora.slice(3, 5));
}

/** 870 → "14:30" */
export const horaDe = (minutos: number) =>
  `${String(Math.floor(minutos / 60)).padStart(2, "0")}:${String(minutos % 60).padStart(2, "0")}`;

/** "2026-12-21T14:30:00" → "2026-12-21" */
export const dataDe = (dataHora: string): Data => dataHora.slice(0, 10);

/** Data e minutos de "agora" no fuso da empresa (IANA). */
export function agoraNoFuso(fuso: string, agora = new Date()): { data: Data; minutos: number } {
  const partes = Object.fromEntries(
    new Intl.DateTimeFormat("en-CA", {
      timeZone: fuso, year: "numeric", month: "2-digit", day: "2-digit", hour: "2-digit", minute: "2-digit", hourCycle: "h23",
    }).formatToParts(agora).map((p) => [p.type, p.value]),
  );
  return { data: `${partes.year}-${partes.month}-${partes.day}`, minutos: Number(partes.hour) * 60 + Number(partes.minute) };
}

/** Faixas de trabalho (em minutos) de um dia da semana. */
export const expediente = (horarios: FaixaHorario[], dia: DiaSemana) =>
  horarios.filter((h) => h.diaSemana === dia).map((h) => ({ inicio: minutosDe(h.inicio), fim: minutosDe(h.fim) }));

/**
 * Horas que a grade da tela mostra: da primeira entrada à última saída dos dias exibidos, em horas cheias,
 * esticando para caber o que estiver fora da grade (encaixes). Sem grade nenhuma: 08h às 18h.
 */
export function horasVisiveis(faixas: { inicio: number; fim: number }[]): { inicio: number; fim: number } {
  if (faixas.length === 0) return { inicio: 8 * 60, fim: 18 * 60 };
  const inicio = Math.min(...faixas.map((f) => f.inicio));
  const fim = Math.max(...faixas.map((f) => f.fim));
  return { inicio: Math.floor(inicio / 60) * 60, fim: Math.min(24 * 60, Math.ceil(fim / 60) * 60) };
}

// ---------------- Sobreposição ----------------

export interface Posicao { coluna: number; colunas: number }

/**
 * Itens que se sobrepõem ficam lado a lado: cada grupo de itens encadeados divide a largura em colunas,
 * e cada item vai para a primeira coluna livre. Itens só encostados (um acaba quando o outro começa) não dividem.
 */
export function distribuirEmColunas<T extends { id: string; inicio: number; fim: number }>(itens: T[]): Map<string, Posicao> {
  const ordenados = [...itens].sort((a, b) => a.inicio - b.inicio || b.fim - a.fim);
  const posicoes = new Map<string, Posicao>();
  let grupo: { id: string; coluna: number }[] = [];
  let fimDoGrupo = -1;
  let finsDasColunas: number[] = [];

  const fecharGrupo = () => {
    for (const g of grupo) posicoes.set(g.id, { coluna: g.coluna, colunas: finsDasColunas.length });
    grupo = [];
    finsDasColunas = [];
  };

  for (const item of ordenados) {
    if (item.inicio >= fimDoGrupo) fecharGrupo();
    let coluna = finsDasColunas.findIndex((fim) => fim <= item.inicio);
    if (coluna === -1) coluna = finsDasColunas.push(item.fim) - 1;
    else finsDasColunas[coluna] = item.fim;
    grupo.push({ id: item.id, coluna });
    fimDoGrupo = Math.max(fimDoGrupo, item.fim);
  }
  fecharGrupo();
  return posicoes;
}

// ---------------- Textos ----------------

const formato = (opcoes: Intl.DateTimeFormatOptions) => new Intl.DateTimeFormat("pt-BR", { timeZone: "UTC", ...opcoes });
const fDiaCompleto = formato({ weekday: "long", day: "numeric", month: "long", year: "numeric" });
const fDiaMes = formato({ day: "numeric", month: "long" });
const fMesAno = formato({ month: "long", year: "numeric" });
const fDiaSemanaCurto = formato({ weekday: "short" });
const fCurta = formato({ day: "2-digit", month: "2-digit" });

const emData = (data: Data) => new Date(paraUtc(data));

/** "segunda-feira, 21 de dezembro de 2026" · "21 – 27 de dezembro de 2026" · "dezembro de 2026" */
export function tituloDoPeriodo(visao: Visao, data: Data): string {
  if (visao === "dia") return fDiaCompleto.format(emData(data));
  if (visao === "mes") return fMesAno.format(emData(data));
  const dias = diasDaSemana(data);
  const [primeiro, ultimo] = [dias[0], dias[6]];
  const ano = ultimo.slice(0, 4);
  if (primeiro.slice(0, 7) === ultimo.slice(0, 7)) return `${Number(primeiro.slice(8))} – ${fDiaMes.format(emData(ultimo))} de ${ano}`;
  const inicio = fDiaMes.format(emData(primeiro)) + (primeiro.slice(0, 4) !== ano ? ` de ${primeiro.slice(0, 4)}` : "");
  return `${inicio} – ${fDiaMes.format(emData(ultimo))} de ${ano}`;
}

/** "seg." */
export const diaSemanaCurto = (data: Data) => fDiaSemanaCurto.format(emData(data));
/** "21/12" */
export const dataCurta = (data: Data) => fCurta.format(emData(data));
/** "segunda-feira, 21 de dezembro de 2026" */
export const dataPorExtenso = (data: Data) => fDiaCompleto.format(emData(data));
