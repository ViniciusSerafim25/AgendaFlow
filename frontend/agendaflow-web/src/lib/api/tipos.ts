/** Contratos da API (espelham os records de AgendaFlow.Application). */

export type Papel = "Dono" | "Recepcao";

export interface EmpresaResumo {
  id: string;
  nome: string;
  slug: string;
  /** IANA, ex.: "America/Sao_Paulo". A agenda usa para saber "hoje" e a hora atual da empresa. */
  fusoHorario: string;
}

export interface UsuarioLogado {
  id: string;
  nome: string;
  email: string;
  papel: Papel;
  empresa: EmpresaResumo;
}

export interface Sessao {
  tokenAcesso: string;
  expiraEm: string;
  usuario: UsuarioLogado;
}

export interface Pagina<T> {
  itens: T[];
  total: number;
  numero: number;
  tamanho: number;
}

export interface Cliente {
  id: string;
  nome: string;
  telefone: string;
  email: string | null;
  observacoes: string | null;
  criadoEm: string;
}

export interface ClienteRequest {
  nome: string;
  telefone: string;
  email: string | null;
  observacoes: string | null;
}

export interface Servico {
  id: string;
  nome: string;
  descricao: string | null;
  duracaoMinutos: number;
  intervaloAposMinutos: number;
  preco: number;
  ativo: boolean;
}

export type ServicoRequest = Omit<Servico, "id" | "ativo">;

/** 0 = domingo … 6 = sábado (DayOfWeek do .NET). */
export type DiaSemana = 0 | 1 | 2 | 3 | 4 | 5 | 6;

export interface FaixaHorario {
  diaSemana: DiaSemana;
  /** "HH:mm" ao enviar; a API devolve "HH:mm:ss". */
  inicio: string;
  fim: string;
}

export interface ProfissionalResumo {
  id: string;
  nome: string;
  email: string | null;
  telefone: string | null;
  ativo: boolean;
  servicoIds: string[];
}

export interface ProfissionalDetalhe extends ProfissionalResumo {
  horarios: FaixaHorario[];
}

export interface ProfissionalRequest {
  nome: string;
  email: string | null;
  telefone: string | null;
}

// ---------------- Agenda ----------------
// Horários "locais" vêm no fuso da empresa, sem deslocamento: "2026-12-21T14:30:00". Ao enviar: "2026-12-21T14:30".

export type StatusAgendamento = "Pendente" | "Confirmado" | "Concluido" | "Cancelado" | "NaoCompareceu";

export interface Agendamento {
  id: string;
  clienteId: string;
  clienteNome: string;
  clienteTelefone: string;
  profissionalId: string;
  profissionalNome: string;
  servicoId: string;
  servicoNome: string;
  inicio: string;
  fim: string;
  /** Fim + intervalo depois do atendimento: até quando a agenda do profissional fica ocupada. */
  ocupadoAte: string;
  inicioUtc: string;
  preco: number;
  status: StatusAgendamento;
  origem: "Painel" | "PaginaPublica";
  observacoes: string | null;
  motivoCancelamento: string | null;
  /** Versão (rowversion, base64) que a tela tinha: devolvida em toda alteração. */
  versao: string;
}

export interface MarcarRequest {
  clienteId: string;
  profissionalId: string;
  servicoId: string;
  inicio: string;
  observacoes: string | null;
  encaixe: boolean;
}

export interface RemarcarRequest {
  profissionalId: string;
  inicio: string;
  versao: string;
  encaixe: boolean;
}

export interface Disponibilidade {
  data: string;
  servicoId: string;
  duracaoMinutos: number;
  profissionais: { profissionalId: string; profissionalNome: string; horarios: string[] }[];
}

export interface Bloqueio {
  id: string;
  /** null = empresa toda. */
  profissionalId: string | null;
  profissionalNome: string | null;
  inicio: string;
  fim: string;
  motivo: string | null;
}

export interface BloqueioRequest {
  profissionalId: string | null;
  inicio: string;
  fim: string;
  motivo: string | null;
}

export interface BloqueioCriado {
  bloqueio: Bloqueio;
  agendamentosAfetados: Agendamento[];
}

// ---------------- Página pública ----------------

export interface PaginaPublica {
  nome: string;
  slug: string;
  telefone: string | null;
  email: string | null;
  endereco: string | null;
  /** Primeiro e último dia com agendamento possível, no fuso da empresa. */
  primeiroDia: string;
  ultimoDia: string;
  antecedenciaMinimaMinutos: number;
  confirmacaoAutomatica: boolean;
  servicos: { id: string; nome: string; descricao: string | null; duracaoMinutos: number; preco: number }[];
  profissionais: { id: string; nome: string; servicoIds: string[] }[];
}

export interface PedidoPublico {
  servicoId: string;
  /** null = qualquer profissional. */
  profissionalId: string | null;
  inicio: string;
  nome: string;
  telefone: string;
  email: string | null;
  observacoes: string | null;
}

export interface AgendamentoPublico {
  status: StatusAgendamento;
  inicio: string;
  fim: string;
  servicoNome: string;
  profissionalNome: string;
  preco: number;
  podeCancelar: boolean;
  cancelavelAte: string;
}

export interface MarcacaoPublica {
  codigo: string;
  agendamento: AgendamentoPublico;
}
