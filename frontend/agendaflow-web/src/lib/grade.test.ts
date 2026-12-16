import { describe, expect, it } from "vitest";
import { copiarParaDiasUteis, daApi, horasNaSemana, paraApi, proximaFaixa } from "./grade";

describe("grade", () => {
  const daApiExemplo = daApi([
    { diaSemana: 1, inicio: "13:00:00", fim: "18:00:00" },
    { diaSemana: 1, inicio: "08:00:00", fim: "12:00:00" },
    { diaSemana: 6, inicio: "09:00:00", fim: "13:00:00" },
  ]);

  it("agrupa por dia, ordena e encurta as horas", () => {
    expect(daApiExemplo[1]).toEqual([{ inicio: "08:00", fim: "12:00" }, { inicio: "13:00", fim: "18:00" }]);
    expect(daApiExemplo[0]).toEqual([]);
  });

  it("volta para o formato da API sem perder nada", () => {
    expect(paraApi(daApiExemplo)).toEqual([
      { diaSemana: 1, inicio: "08:00", fim: "12:00" },
      { diaSemana: 1, inicio: "13:00", fim: "18:00" },
      { diaSemana: 6, inicio: "09:00", fim: "13:00" },
    ]);
  });

  it("copia segunda para terça a sexta, sem mexer no fim de semana", () => {
    const copia = copiarParaDiasUteis(daApiExemplo, 1);
    for (const dia of [2, 3, 4, 5] as const) expect(copia[dia]).toEqual(daApiExemplo[1]);
    expect(copia[6]).toEqual(daApiExemplo[6]);
    copia[2][0].inicio = "07:00";
    expect(copia[1][0].inicio).toBe("08:00"); // cópia de verdade, não a mesma referência
  });

  it("sugere a próxima faixa depois da última", () => {
    expect(proximaFaixa([])).toEqual({ inicio: "09:00", fim: "18:00" });
    expect(proximaFaixa([{ inicio: "08:00", fim: "12:00" }])).toEqual({ inicio: "13:00", fim: "17:00" });
    expect(proximaFaixa([{ inicio: "18:00", fim: "22:30" }])).toEqual({ inicio: "23:00", fim: "23:55" });
  });

  it("soma as horas da semana", () => expect(horasNaSemana(daApiExemplo)).toBe(13));
});
