"use client";

import { useEffect, useId, useLayoutEffect, useRef, type ReactNode } from "react";

/**
 * Modal com o <dialog> nativo: prende o foco, fecha com Esc e devolve o foco a quem abriu.
 * Fecha também quando a página é escondida pela navegação (Activity do Next mantém a página montada).
 */
export function Modal({ aberto, aoFechar, titulo, descricao, children, largura = "max-w-lg" }: {
  aberto: boolean;
  aoFechar: () => void;
  titulo: string;
  descricao?: string;
  children: ReactNode;
  largura?: string;
}) {
  const ref = useRef<HTMLDialogElement>(null);
  const idTitulo = useId();

  useEffect(() => {
    const dialogo = ref.current;
    if (!dialogo) return;
    if (aberto && !dialogo.open) dialogo.showModal();
    if (!aberto && dialogo.open) dialogo.close();
  }, [aberto]);

  useLayoutEffect(() => {
    const dialogo = ref.current;
    return () => dialogo?.close();
  }, []);

  return (
    <dialog
      ref={ref}
      onClose={aoFechar}
      // Clique no fundo escuro (fora do conteúdo) fecha.
      onClick={(e) => e.target === ref.current && aoFechar()}
      aria-labelledby={idTitulo}
      className={`m-auto w-[calc(100%-2rem)] ${largura} rounded-xl bg-superficie p-0 text-stone-900 shadow-xl`}
    >
      {aberto && (
        <div className="p-5 sm:p-6">
          <div className="mb-5 flex items-start justify-between gap-4">
            <div>
              <h2 id={idTitulo} className="text-lg font-semibold">{titulo}</h2>
              {descricao && <p className="mt-1 text-sm text-stone-600">{descricao}</p>}
            </div>
            <button type="button" onClick={aoFechar} className="-m-1 rounded-md p-1 text-stone-500 hover:bg-stone-100" aria-label="Fechar">
              <svg viewBox="0 0 20 20" className="size-5" fill="currentColor" aria-hidden="true">
                <path d="M6.3 5.3a1 1 0 0 0-1.4 1.4L8.6 10l-3.7 3.3a1 1 0 1 0 1.4 1.4L10 11.4l3.7 3.3a1 1 0 0 0 1.4-1.4L11.4 10l3.7-3.3a1 1 0 0 0-1.4-1.4L10 8.6 6.3 5.3Z" />
              </svg>
            </button>
          </div>
          {children}
        </div>
      )}
    </dialog>
  );
}
