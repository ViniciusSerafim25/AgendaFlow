import type { FieldValues, Path, UseFormSetError } from "react-hook-form";
import { ErroApi, mensagemDoErro } from "./api/cliente";

/**
 * Leva os erros por campo da API (400) para os campos do formulário e devolve a mensagem geral
 * (regra de negócio 422, conflito 409, sem conexão...). Campos que o formulário não tem entram na mensagem.
 */
export function aplicarErrosDaApi<T extends FieldValues>(
  erro: unknown,
  setError: UseFormSetError<T>,
  campos: readonly Path<T>[],
): string | null {
  if (!(erro instanceof ErroApi)) return mensagemDoErro(erro);

  const sobras: string[] = [];
  for (const [campo, mensagens] of Object.entries(erro.erros)) {
    if ((campos as readonly string[]).includes(campo)) {
      setError(campo as Path<T>, { type: "servidor", message: mensagens[0] }, { shouldFocus: true });
    } else {
      sobras.push(...mensagens);
    }
  }
  if (Object.keys(erro.erros).length > 0) return sobras.length ? sobras.join(" ") : null;
  return mensagemDoErro(erro);
}

/** Mensagem única para formulários sem campos ligados à API: junta os erros por campo (400) ou usa a geral. */
export function mensagemComCampos(erro: unknown): string {
  if (erro instanceof ErroApi && Object.keys(erro.erros).length > 0) return Object.values(erro.erros).flat().join(" ");
  return mensagemDoErro(erro);
}
