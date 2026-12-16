import { describe, expect, it } from "vitest";
import { formatarDuracao, formatarMoeda, formatarTelefone, gerarSlug, mascararMoeda } from "./formatos";

describe("formatarTelefone", () => {
  it.each([
    ["11987654321", "(11) 98765-4321"],
    ["1133334444", "(11) 3333-4444"],
    ["5511987654321", "+55 (11) 98765-4321"],
    ["(11) 9876", "(11) 9876"],
    ["119876543", "(11) 9876-543"],
    ["1", "(1"],
    ["", ""],
  ])("%s → %s", (entrada, esperado) => expect(formatarTelefone(entrada)).toBe(esperado));
});

describe("dinheiro", () => {
  it("formata em reais", () => expect(formatarMoeda(45.9).replace(/\s/g, " ")).toBe("R$ 45,90"));
  it.each([
    ["4590", "45,90", 45.9],
    ["R$ 0,05", "0,05", 0.05],
    ["", "0,00", 0],
    ["123456", "1.234,56", 1234.56],
  ])("máscara %s → %s", (entrada, texto, valor) => expect(mascararMoeda(entrada)).toEqual({ texto, valor }));
});

describe("formatarDuracao", () => {
  it.each([[45, "45 min"], [60, "1h"], [90, "1h30"], [125, "2h05"]])("%i → %s", (m, t) => expect(formatarDuracao(m)).toBe(t));
});

describe("gerarSlug", () => {
  it.each([
    ["Barbearia do Zé", "barbearia-do-ze"],
    ["  Clínica São João!! ", "clinica-sao-joao"],
    ["Estúdio & Spa", "estudio-spa"],
  ])("%s → %s", (nome, slug) => expect(gerarSlug(nome)).toBe(slug));
});
