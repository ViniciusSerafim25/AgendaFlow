/** Contratos da API (espelham os records de AgendaFlow.Application). */

export type Papel = "Dono" | "Recepcao";

export interface EmpresaResumo {
  id: string;
  nome: string;
  slug: string;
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
