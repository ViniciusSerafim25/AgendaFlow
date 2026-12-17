import { describe, expect, it } from "vitest";
import { nomeDoMesAnterior, porcentagem, somarMes, variacao } from "./dashboard";

describe("dashboard", () => {
  it("navega entre meses atravessando o ano", () => {
    expect(somarMes("2026-12", 1)).toBe("2027-01");
    expect(somarMes("2026-01", -1)).toBe("2025-12");
    expect(somarMes("2026-03", 0)).toBe("2026-03");
  });

  it("nomeia o mês anterior", () => {
    expect(nomeDoMesAnterior("2026-12")).toBe("novembro");
    expect(nomeDoMesAnterior("2026-01")).toBe("dezembro");
  });

  it("variação arredonda e não inventa porcentagem sem base", () => {
    expect(variacao(150, 100)).toEqual({ sentido: "subiu", porcento: 50 });
    expect(variacao(50, 200)).toEqual({ sentido: "caiu", porcento: 75 });
    expect(variacao(100, 100)).toEqual({ sentido: "igual", porcento: 0 });
    expect(variacao(10, 0)).toEqual({ sentido: "sem-base", porcento: null });
    expect(variacao(0, 0)).toEqual({ sentido: "sem-base", porcento: null });
  });

  it("porcentagem sem todo é nula", () => {
    expect(porcentagem(1, 3)).toBe(33);
    expect(porcentagem(0, 0)).toBeNull();
  });
});
