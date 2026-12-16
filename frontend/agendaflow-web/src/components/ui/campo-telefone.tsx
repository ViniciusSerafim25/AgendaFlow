"use client";

import type { ComponentProps } from "react";
import { formatarTelefone, soDigitos } from "@/lib/formatos";
import { CampoTexto } from "./campos";

/**
 * Campo de telefone com máscara. Guarda o texto formatado; a API normaliza para dígitos.
 * Apagar um caractere da máscara ("-", ")") apaga também o dígito antes dele, senão o cursor "trava".
 */
export function CampoTelefone({ valor, aoMudar, ...resto }:
  Omit<ComponentProps<typeof CampoTexto>, "value" | "onChange"> & { valor: string; aoMudar: (v: string) => void }) {
  return (
    <CampoTexto
      type="tel"
      inputMode="tel"
      autoComplete="tel"
      placeholder="(11) 98765-4321"
      value={valor}
      onChange={(e) => {
        let digitos = soDigitos(e.target.value);
        const apagou = e.target.value.length < valor.length;
        if (apagou && digitos === soDigitos(valor)) digitos = digitos.slice(0, -1);
        aoMudar(formatarTelefone(digitos));
      }}
      {...resto}
    />
  );
}
