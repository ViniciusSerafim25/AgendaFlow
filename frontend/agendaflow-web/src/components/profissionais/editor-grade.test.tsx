import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { daApi, gradeVazia, paraApi } from "@/lib/grade";
import { EditorGrade } from "./editor-grade";

describe("EditorGrade", () => {
  it("marca a segunda, adiciona a faixa da tarde, copia para os dias úteis e salva", async () => {
    const usuario = userEvent.setup();
    const aoSalvar = vi.fn().mockResolvedValue(null);
    render(<EditorGrade inicial={gradeVazia()} aoSalvar={aoSalvar} />);

    const salvar = screen.getByRole("button", { name: "Salvar grade" });
    expect(salvar).toBeDisabled(); // nada mudou ainda

    await usuario.click(screen.getByRole("checkbox", { name: "Segunda" }));
    const fim = screen.getByLabelText("Segunda, fim da faixa 1");
    await usuario.clear(fim);
    await usuario.type(fim, "12:00");
    await usuario.click(screen.getByRole("button", { name: /\+ Faixa/ }));
    await usuario.click(screen.getByRole("button", { name: "Copiar para terça a sexta" }));
    await usuario.click(salvar);

    const enviada = paraApi(aoSalvar.mock.calls[0][0]);
    expect(enviada.filter((f) => f.diaSemana === 1)).toEqual([
      { diaSemana: 1, inicio: "09:00", fim: "12:00" },
      { diaSemana: 1, inicio: "13:00", fim: "17:00" },
    ]);
    expect(new Set(enviada.map((f) => f.diaSemana))).toEqual(new Set([1, 2, 3, 4, 5]));
    expect(await screen.findByRole("button", { name: "Salvar grade" })).toBeDisabled(); // salvo
  });

  it("mostra a mensagem da API quando a grade é recusada e mantém a edição", async () => {
    const usuario = userEvent.setup();
    const aoSalvar = vi.fn().mockResolvedValue("Há faixas de horário sobrepostas no mesmo dia.");
    render(<EditorGrade inicial={daApi([{ diaSemana: 2, inicio: "09:00:00", fim: "12:00:00" }])} aoSalvar={aoSalvar} />);

    await usuario.click(screen.getByRole("button", { name: /\+ Faixa/ }));
    await usuario.click(screen.getByRole("button", { name: "Salvar grade" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("sobrepostas");
    expect(screen.getByRole("button", { name: "Salvar grade" })).toBeEnabled();
    expect(screen.getByRole("button", { name: "Descartar" })).toBeInTheDocument();
  });

  it("somente leitura: sem botões de edição", () => {
    render(<EditorGrade inicial={daApi([{ diaSemana: 1, inicio: "08:00:00", fim: "12:00:00" }])} somenteLeitura aoSalvar={vi.fn()} />);
    expect(screen.queryByRole("button")).not.toBeInTheDocument();
    expect(screen.getByRole("checkbox", { name: "Segunda" })).toBeDisabled();
    expect(screen.getByText("4 horas por semana")).toBeInTheDocument();
  });
});
