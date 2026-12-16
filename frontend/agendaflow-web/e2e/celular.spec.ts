import { expect, test } from "@playwright/test";
import { cadastrar } from "./apoio";

test("no celular, o menu vira gaveta e fecha ao navegar", async ({ page }) => {
  await cadastrar(page);
  await page.getByRole("button", { name: "Abrir menu" }).click();
  const menu = page.getByRole("dialog", { name: "Menu" });
  await menu.getByRole("link", { name: "Clientes" }).click();
  await expect(page.getByRole("heading", { name: "Clientes" })).toBeVisible();
  await expect(menu).toBeHidden();
});
