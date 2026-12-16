import { useSyncExternalStore } from "react";

const nada = () => () => {};

/** false no HTML do servidor e até o React assumir a página; true depois. */
export function useHidratado() {
  return useSyncExternalStore(nada, () => true, () => false);
}
