/** Onde fica a escolha da pessoa: "claro" ou "escuro". Sem escolha, segue o tema do aparelho. */
export const CHAVE_TEMA = "agendaflow:tema";

/**
 * Roda no <head>, antes da página aparecer: põe a classe .dark no <html> já na primeira pintura,
 * para a tela não piscar clara antes de ficar escura.
 */
export const SCRIPT_TEMA = `(function(){try{var t=localStorage.getItem("${CHAVE_TEMA}");var e=t==="escuro"||(t!=="claro"&&window.matchMedia("(prefers-color-scheme: dark)").matches);document.documentElement.classList.toggle("dark",e)}catch(_){}})();`;
