import { describe, expect, it } from "vitest";
import {
  agoraNoFuso, diaDaSemana, diasDaSemana, diasDoMes, distribuirEmColunas, ehData, expediente, horaDe, horasVisiveis,
  minutosDe, navegar, periodoDaVisao, somarDias, somarMeses, tituloDoPeriodo,
} from "./agenda";

describe("datas", () => {
  it("soma dias atravessando mês e ano", () => {
    expect(somarDias("2026-12-31", 1)).toBe("2027-01-01");
    expect(somarDias("2028-03-01", -1)).toBe("2028-02-29"); // bissexto
  });

  it("sabe o dia da semana (0 = domingo)", () => {
    expect(diaDaSemana("2026-12-20")).toBe(0);
    expect(diaDaSemana("2026-12-21")).toBe(1);
  });

  it("semana de segunda a domingo, mesmo cruzando o ano", () => {
    expect(diasDaSemana("2026-12-31")).toEqual([
      "2026-12-28", "2026-12-29", "2026-12-30", "2026-12-31", "2027-01-01", "2027-01-02", "2027-01-03",
    ]);
    expect(diasDaSemana("2026-12-27")[0]).toBe("2026-12-21"); // domingo é o último dia
  });

  it("mês em semanas inteiras", () => {
    const dez = diasDoMes("2026-12-15"); // 1º de dezembro de 2026 é terça
    expect(dez[0]).toBe("2026-11-30");
    expect(dez.at(-1)).toBe("2027-01-03");
    expect(dez.length).toBe(35);
    expect(diasDoMes("2027-02-10").length).toBe(28); // fevereiro de 2027: começa na segunda e cabe em 4 semanas
    expect(diasDoMes("2026-03-10").length).toBe(42); // março de 2026: começa no domingo, 6 linhas
  });

  it("soma meses sem pular para o mês seguinte", () => {
    expect(somarMeses("2027-01-31", 1)).toBe("2027-02-28");
    expect(somarMeses("2026-12-15", 1)).toBe("2027-01-15");
    expect(somarMeses("2027-01-15", -1)).toBe("2026-12-15");
  });

  it("navega e calcula o período de cada visão", () => {
    expect(navegar("dia", "2026-12-31", 1)).toBe("2027-01-01");
    expect(navegar("semana", "2026-12-21", -1)).toBe("2026-12-14");
    expect(navegar("mes", "2026-03-31", -1)).toBe("2026-02-28");
    expect(periodoDaVisao("semana", "2026-12-24")).toEqual({ de: "2026-12-21", ate: "2026-12-27" });
    expect(periodoDaVisao("dia", "2026-12-24")).toEqual({ de: "2026-12-24", ate: "2026-12-24" });
  });

  it("reconhece só datas válidas", () => {
    expect(ehData("2026-12-21")).toBe(true);
    expect(ehData("2026-02-30")).toBe(false);
    expect(ehData("21/12/2026")).toBe(false);
    expect(ehData(null)).toBe(false);
  });

  it("títulos em português", () => {
    expect(tituloDoPeriodo("dia", "2026-12-21")).toBe("segunda-feira, 21 de dezembro de 2026");
    expect(tituloDoPeriodo("mes", "2026-12-21")).toBe("dezembro de 2026");
    expect(tituloDoPeriodo("semana", "2026-12-21")).toBe("21 – 27 de dezembro de 2026");
    expect(tituloDoPeriodo("semana", "2026-12-31")).toBe("28 de dezembro de 2026 – 3 de janeiro de 2027");
  });
});

describe("horas", () => {
  it("converte entre texto e minutos, sem passar por fuso", () => {
    expect(minutosDe("2026-12-21T14:30:00")).toBe(870);
    expect(minutosDe("09:15:00")).toBe(555);
    expect(horaDe(555)).toBe("09:15");
  });

  it("descobre data e hora no fuso da empresa, não no do computador", () => {
    const instante = new Date("2026-12-21T02:30:00Z");
    expect(agoraNoFuso("America/Sao_Paulo", instante)).toEqual({ data: "2026-12-20", minutos: 23 * 60 + 30 });
    expect(agoraNoFuso("Asia/Tokyo", instante)).toEqual({ data: "2026-12-21", minutos: 11 * 60 + 30 });
  });

  it("expediente do dia e horas visíveis", () => {
    const grade = [
      { diaSemana: 1 as const, inicio: "08:30:00", fim: "12:00:00" },
      { diaSemana: 1 as const, inicio: "13:00:00", fim: "17:45:00" },
      { diaSemana: 2 as const, inicio: "10:00:00", fim: "20:00:00" },
    ];
    expect(expediente(grade, 1)).toEqual([{ inicio: 510, fim: 720 }, { inicio: 780, fim: 1065 }]);
    expect(horasVisiveis(expediente(grade, 1))).toEqual({ inicio: 480, fim: 1080 });
    expect(horasVisiveis([])).toEqual({ inicio: 480, fim: 1080 });
  });
});

describe("distribuirEmColunas", () => {
  const item = (id: string, inicio: number, fim: number) => ({ id, inicio, fim });

  it("itens separados ou só encostados ocupam a largura toda", () => {
    const r = distribuirEmColunas([item("a", 600, 630), item("b", 630, 660)]);
    expect(r.get("a")).toEqual({ coluna: 0, colunas: 1 });
    expect(r.get("b")).toEqual({ coluna: 0, colunas: 1 });
  });

  it("sobrepostos dividem; a coluna liberada é reaproveitada no mesmo grupo", () => {
    // a: 9–10, b: 9:30–11, c: 10–10:30 (cabe na coluna de a), d: 12–13 (outro grupo)
    const r = distribuirEmColunas([item("c", 600, 630), item("a", 540, 600), item("b", 570, 660), item("d", 720, 780)]);
    expect(r.get("a")).toEqual({ coluna: 0, colunas: 2 });
    expect(r.get("b")).toEqual({ coluna: 1, colunas: 2 });
    expect(r.get("c")).toEqual({ coluna: 0, colunas: 2 });
    expect(r.get("d")).toEqual({ coluna: 0, colunas: 1 });
  });

  it("três ao mesmo tempo", () => {
    const r = distribuirEmColunas([item("a", 600, 660), item("b", 600, 660), item("c", 615, 645)]);
    expect([...r.values()].map((p) => p.colunas)).toEqual([3, 3, 3]);
    expect(new Set([...r.values()].map((p) => p.coluna)).size).toBe(3);
  });
});
