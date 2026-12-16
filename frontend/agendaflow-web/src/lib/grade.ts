/** Grade semanal no editor: faixas agrupadas por dia. Converte de/para o formato da API. */
import type { DiaSemana, FaixaHorario } from "./api/tipos";
import { horaCurta } from "./formatos";

export interface Faixa { inicio: string; fim: string }
export type Grade = Record<DiaSemana, Faixa[]>;

export const DIAS_UTEIS: DiaSemana[] = [1, 2, 3, 4, 5];

export function gradeVazia(): Grade {
  return { 0: [], 1: [], 2: [], 3: [], 4: [], 5: [], 6: [] };
}

export function daApi(faixas: FaixaHorario[]): Grade {
  const grade = gradeVazia();
  for (const f of faixas) grade[f.diaSemana].push({ inicio: horaCurta(f.inicio), fim: horaCurta(f.fim) });
  for (const dia of Object.values(grade)) dia.sort((a, b) => a.inicio.localeCompare(b.inicio));
  return grade;
}

export function paraApi(grade: Grade): FaixaHorario[] {
  return (Object.entries(grade) as [string, Faixa[]][]).flatMap(([dia, faixas]) =>
    faixas.map((f) => ({ diaSemana: Number(dia) as DiaSemana, inicio: f.inicio, fim: f.fim })),
  );
}

/** Próxima faixa sugerida ao clicar em "adicionar": depois da última do dia, ou o horário comercial. */
export function proximaFaixa(faixas: Faixa[]): Faixa {
  const ultima = faixas.at(-1);
  if (!ultima) return { inicio: "09:00", fim: "18:00" };
  const [h, m] = ultima.fim.split(":").map(Number);
  const inicio = Math.min(h * 60 + m + 60, 23 * 60);
  const fim = Math.min(inicio + 4 * 60, 23 * 60 + 55);
  const hora = (min: number) => `${String(Math.floor(min / 60)).padStart(2, "0")}:${String(min % 60).padStart(2, "0")}`;
  return { inicio: hora(inicio), fim: hora(fim) };
}

/** Copia as faixas de um dia para os dias úteis (os outros dias ficam como estão). */
export function copiarParaDiasUteis(grade: Grade, origem: DiaSemana): Grade {
  const copia = { ...grade };
  for (const dia of DIAS_UTEIS) copia[dia] = grade[origem].map((f) => ({ ...f }));
  return copia;
}

/** Total de horas na semana, para o resumo. */
export function horasNaSemana(grade: Grade): number {
  const minutos = (h: string) => Number(h.slice(0, 2)) * 60 + Number(h.slice(3, 5));
  return paraApi(grade).reduce((total, f) => total + Math.max(0, minutos(f.fim) - minutos(f.inicio)), 0) / 60;
}
