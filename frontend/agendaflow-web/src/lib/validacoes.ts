/**
 * Formato dos campos, para avisar enquanto a pessoa digita. Quem decide é a API: os limites são os mesmos
 * do backend, mas regras de negócio (duração de 5 em 5, faixas sobrepostas...) ficam só lá.
 */
import { z } from "zod";
import { soDigitos } from "./formatos";

export const nome = (maximo: number) =>
  z.string().trim().min(2, "Informe pelo menos 2 letras.").max(maximo, `Até ${maximo} caracteres.`);

export const telefone = z
  .string()
  .refine((v) => soDigitos(v).length >= 10 && soDigitos(v).length <= 13, "Telefone com DDD, ex.: (11) 98765-4321.");

export const telefoneOpcional = z
  .string()
  .refine((v) => !soDigitos(v) || (soDigitos(v).length >= 10 && soDigitos(v).length <= 13), "Telefone com DDD, ex.: (11) 98765-4321.");

export const email = z.string().trim().min(1, "Informe o e-mail.").max(256).pipe(z.email("E-mail inválido."));

export const emailOpcional = z
  .string()
  .trim()
  .max(256)
  .refine((v) => !v || z.email().safeParse(v).success, "E-mail inválido.");

export const senha = z.string().min(8, "A senha precisa de pelo menos 8 caracteres.").max(100);

/** Texto opcional: vazio vira null para a API. */
export const vazioParaNull = (v: string) => (v.trim() ? v.trim() : null);
