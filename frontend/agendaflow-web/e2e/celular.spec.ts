import { expect, test } from "@playwright/test";
import { cadastrar, empresaComAgenda } from "./apoio";

test("no celular, o menu vira gaveta e fecha ao navegar", async ({ page }) => {
  await cadastrar(page);
  await page.getByRole("button", { name: "Abrir menu" }).click();
  const menu = page.getByRole("dialog", { name: "Menu" });
  await menu.getByRole("link", { name: "Clientes" }).click();
  await expect(page.getByRole("heading", { name: "Clientes" })).toBeVisible();
  await expect(menu).toBeHidden();
});

test("no celular, a agenda abre na visão dia", async ({ page }) => {
  const e = await empresaComAgenda(page.request);
  await page.goto("/painel/agenda");
  await expect(page.getByRole("button", { name: "Dia", exact: true })).toHaveAttribute("aria-pressed", "true");
  await expect(page.getByTestId(`coluna-${e.joao.id}`)).toBeAttached();
});
