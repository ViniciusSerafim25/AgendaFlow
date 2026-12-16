import { describe, expect, it, vi } from "vitest";
import { ErroApi } from "./api/cliente";
import { aplicarErrosDaApi } from "./formularios";

describe("aplicarErrosDaApi", () => {
  it("leva erros por campo para os campos e não repete como mensagem geral", () => {
    const setError = vi.fn();
    const erro = new ErroApi(400, "Dados inválidos", undefined, { nome: ["Informe o nome."], email: ["E-mail inválido."] });
    expect(aplicarErrosDaApi(erro, setError, ["nome", "email"])).toBeNull();
    expect(setError).toHaveBeenCalledWith("nome", { type: "servidor", message: "Informe o nome." }, { shouldFocus: true });
    expect(setError).toHaveBeenCalledTimes(2);
  });

  it("erro de campo que o formulário não tem vira mensagem geral", () => {
    const setError = vi.fn();
    const erro = new ErroApi(400, "Dados inválidos", undefined, { token: ["Link inválido ou vencido."] });
    expect(aplicarErrosDaApi(erro, setError, ["novaSenha"])).toBe("Link inválido ou vencido.");
    expect(setError).not.toHaveBeenCalled();
  });

  it("regra de negócio (422) e conflito (409) viram mensagem geral", () => {
    const erro = new ErroApi(422, "Regra de negócio", "A duração vai de 5 a 480 minutos, de 5 em 5.");
    expect(aplicarErrosDaApi(erro, vi.fn(), ["nome"])).toBe("A duração vai de 5 a 480 minutos, de 5 em 5.");
  });

  it("falha de rede tem mensagem própria", () => {
    expect(aplicarErrosDaApi(new TypeError("Failed to fetch"), vi.fn(), [])).toMatch(/Sem conexão/);
  });
});
