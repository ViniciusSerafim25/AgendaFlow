"use client";

import { Botao } from "./botao";
import { Modal } from "./modal";

/** Pergunta antes de uma ação destrutiva. */
export function Confirmacao({ aberto, titulo, mensagem, rotuloConfirmar, perigo = true, carregando, aoConfirmar, aoCancelar }: {
  aberto: boolean;
  titulo: string;
  mensagem: string;
  rotuloConfirmar: string;
  perigo?: boolean;
  carregando?: boolean;
  aoConfirmar: () => void;
  aoCancelar: () => void;
}) {
  return (
    <Modal aberto={aberto} aoFechar={aoCancelar} titulo={titulo} largura="max-w-md">
      <p className="text-sm text-stone-700">{mensagem}</p>
      <div className="mt-6 flex justify-end gap-2">
        <Botao variante="secundario" onClick={aoCancelar}>Cancelar</Botao>
        <Botao variante={perigo ? "perigo" : "primario"} carregando={carregando} onClick={aoConfirmar}>{rotuloConfirmar}</Botao>
      </div>
    </Modal>
  );
}
