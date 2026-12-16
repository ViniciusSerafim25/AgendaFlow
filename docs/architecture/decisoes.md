# Decisões de arquitetura

Registro das decisões que moldam o AgendaFlow: o que foi escolhido, por quê, e o que foi deixado de lado.
Cada uma muda só quando uma decisão nova a substituir (e a antiga fica registrada aqui).

---

## 1. Multiempresa desde o início, com isolamento em duas camadas

**Contexto.** O cadastro self-service e a página pública `/empresa/{slug}` já pressupõem várias empresas na mesma
plataforma. Adicionar o conceito de empresa depois, com dados gravados, exigiria mexer em toda tabela e toda consulta.

**Decisão.** Banco e esquema compartilhados, com a coluna `EmpresaId` em todo dado de empresa
(interface `IPertenceAEmpresa` no Domain). O isolamento é garantido em duas camadas independentes:

1. **Aplicação** (`AppDbContext`):
   - *Leitura:* filtro global do EF Core `EmpresaId == empresa do usuário logado`. Sem usuário logado, nenhuma linha
     volta: o padrão é negar. Fluxos sem login (página pública) usam `IgnoreQueryFilters()` e filtram a empresa
     explicitamente, o que fica visível no código.
   - *Gravação:* com uma empresa logada, gravar ou apagar dado de outra empresa lança exceção antes de chegar ao banco.
2. **Banco**: as chaves estrangeiras são compostas: `(EmpresaId, ProfissionalId)` referencia `Profissionais(EmpresaId, Id)`.
   Mesmo um bug que escape da primeira camada não consegue gravar um agendamento da empresa A com um profissional
   da empresa B.

**Alternativas descartadas.** Um banco por empresa (isolamento físico, mas custo e operação inviáveis para um SaaS
pequeno no Azure SQL) e um esquema por empresa (migrations multiplicadas).

**Provado por:** `IsolamentoEntreEmpresasTests`.

---

## 2. Autenticação com JWT

**Decisão.** Access token JWT de vida curta + refresh token rotativo (guardado com hash no banco, revogável).
O token carrega `empresa_id`, que alimenta o `IEmpresaAtual`. Detalhes na etapa 2.

**Por quê.** Escolha do projeto (portfólio, prática com o padrão mais comum em APIs). Cookie HttpOnly seria
igualmente válido com frontend e API no mesmo domínio; o risco de roubo de token por XSS é tratado mantendo o
access token só em memória no frontend e o refresh token em cookie HttpOnly.

---

## 3. Minimal APIs agrupadas por módulo

Endpoints com `MapGroup` por módulo (clientes, serviços, agenda...), sob o prefixo `/api`.
Menos cerimônia que controllers, e o padrão atual do ASP.NET Core. Os endpoints só traduzem HTTP ↔ caso de uso:
regra de negócio fica no Domain e na Application.

---

## 4. Sem repositório genérico: a Application usa `IAppDbContext`

**Decisão.** A Application depende de uma interface com os `DbSet` do EF Core (só o pacote `Microsoft.EntityFrameworkCore`,
sem o provedor SQL Server). O `AppDbContext` da Infrastructure a implementa.

**Por quê.** O `DbContext` já é unidade de trabalho e repositório. Um `IRepository<T>` genérico por cima esconderia o
LINQ (projeções, `Include`, consultas eficientes) sem ganho real: trocar de ORM não é um objetivo do projeto.
A dependência do núcleo do EF Core na Application é assumida conscientemente; a dependência do banco específico não.

---

## 5. Datas em UTC, horários de trabalho no fuso da empresa

- Instantes (início de agendamento, bloqueios) são `datetimeoffset` gravados sempre em UTC.
- A grade semanal do profissional é `TimeOnly` no horário local da empresa (ex.: 09:00–18:00), porque é assim que as pessoas
  pensam o expediente. A conversão usa o fuso IANA da empresa (`America/Sao_Paulo`), o que já trata horário de verão
  caso ele volte a existir.

---

## 6. Conflito de horários sob concorrência

**Problema.** Dois clientes podem pedir o mesmo horário do mesmo profissional ao mesmo tempo. Checar "está livre?" e
depois gravar não basta: entre a checagem e a gravação, o outro pedido grava. O SQL Server não tem restrição de
exclusão para intervalos (como o `EXCLUDE` do PostgreSQL).

**Decisão (etapa 5).** Transação + `sp_getapplock` com a chave do profissional: pedidos para o *mesmo* profissional
entram em fila; para profissionais diferentes, seguem em paralelo. Dentro da trava, a disponibilidade é conferida de
novo e só então o agendamento é gravado. O índice filtrado `IX_Agendamentos_Ocupacao` (sem os cancelados) torna essa
conferência barata.

Edições simultâneas do *mesmo* agendamento usam concorrência otimista (`rowversion`): quem grava por último recebe 409.

---

## 7. Identificadores `Guid` gerados pelo EF Core

Guids não revelam quantos registros existem nem permitem adivinhar ids de outras empresas nas URLs. O EF Core gera
Guids sequenciais no formato que o SQL Server ordena, evitando a fragmentação do índice clusterizado que Guids
aleatórios causariam.

---

## 8. Preço e duração copiados no agendamento

O agendamento guarda o preço e calcula `Fim`/`OcupadoAte` com a duração do serviço *no momento em que foi marcado*.
Reajustar um serviço não muda o histórico nem os horários já marcados.

---

## 9. Migrations

- Desenvolvimento e testes: aplicadas automaticamente quando a API sobe (`Banco:AplicarMigrationsAoIniciar`).
- Produção (Azure SQL): aplicadas no pipeline de deploy, antes da nova versão entrar no ar, nunca pela própria API
  (evita várias instâncias migrando ao mesmo tempo e dá um ponto de parada se algo falhar).

---

## 10. Testes de integração em SQL Server real

Os testes de integração usam um SQL Server descartável em container (Testcontainers), não o provedor InMemory nem
SQLite: estes não aplicam chaves estrangeiras compostas, índices filtrados, `rowversion` nem o comportamento de
transações e travas do SQL Server, que são justamente o que mais importa testar aqui.
