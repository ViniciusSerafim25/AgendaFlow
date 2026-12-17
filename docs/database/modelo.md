# Modelo de dados

SQL Server (Azure SQL em produção). Gerado pelas migrations do EF Core em
`backend/AgendaFlow.Infrastructure/Persistencia/Migrations`. Todas as datas são `datetimeoffset` em UTC.

```mermaid
erDiagram
    Empresas ||--o{ Usuarios : "tem"
    Usuarios ||--o{ TokensRenovacao : "tem"
    Empresas ||--o{ Clientes : "tem"
    Empresas ||--o{ Servicos : "oferece"
    Empresas ||--o{ Profissionais : "emprega"
    Empresas ||--o{ Bloqueios : "fecha"
    Profissionais ||--o{ ProfissionalServicos : "faz"
    Servicos ||--o{ ProfissionalServicos : "feito por"
    Profissionais ||--o{ HorariosTrabalho : "trabalha"
    Profissionais |o--o{ Bloqueios : "folga"
    Clientes ||--o{ Agendamentos : "marca"
    Profissionais ||--o{ Agendamentos : "atende"
    Servicos ||--o{ Agendamentos : "de"
```

## Tabelas

| Tabela | Conteúdo | Destaques |
|---|---|---|
| **Empresas** | Tenant: nome, `Slug` (página pública), fuso IANA, contato, preferências da página pública | `Slug` único; `rowversion` (configurações salvas em duas abas) |
| **Usuarios** (+ Claims, Logins, Tokens) | Login do painel (ASP.NET Core Identity), papel (Dono, Recepção), `DesativadoEm`; sem senha = convite pendente | Um usuário pertence a uma empresa |
| **TokensRenovacao** | Sessões: hash SHA-256 do token de renovação, família, validade, uso e revogação | O token em si nunca é gravado; apagado em cascata com o usuário |
| **Clientes** | Nome, telefone (só dígitos), e-mail, observações | Telefone único por empresa |
| **Servicos** | Nome, duração, intervalo após, preço `decimal(10,2)`, ativo | |
| **Profissionais** | Nome, contato, ativo | |
| **ProfissionalServicos** | Quem faz qual serviço | PK `(EmpresaId, ProfissionalId, ServicoId)` |
| **HorariosTrabalho** | Grade semanal: dia, início e fim (`time`, horário local) | Várias faixas por dia; o almoço é o vão entre elas |
| **Bloqueios** | Períodos sem atendimento | Sem profissional = empresa toda |
| **Agendamentos** | Cliente + profissional + serviço, início/fim, status, origem, preço copiado | `rowversion`; índice de ocupação filtrado; `CodigoClienteHash` (SHA-256 do link do cliente) |
| **DataProtectionKeys** | Chaves do ASP.NET Core Data Protection (XML) | Sem empresa: são da aplicação; guardadas no banco para os links de convite e de senha valerem depois de reiniciar a API |

## Isolamento entre empresas no banco

Toda tabela de empresa tem `EmpresaId`. Clientes, Serviços e Profissionais têm, além da PK, a chave alternativa
`(EmpresaId, Id)`, e as tabelas que os referenciam usam **chaves estrangeiras compostas**:

```sql
FOREIGN KEY ([EmpresaId], [ProfissionalId]) REFERENCES [Profissionais] ([EmpresaId], [Id])
```

Assim o banco recusa, por exemplo, um agendamento da empresa A com o profissional da empresa B
(ver decisão 1 em `docs/architecture/decisoes.md`).

## Índices pensados para as consultas principais

| Índice | Para |
|---|---|
| `IX_Agendamentos_Ocupacao` `(EmpresaId, ProfissionalId, Inicio)` INCLUDE `(OcupadoAte, Status)` WHERE `Status <> 3` | Conferir conflito e calcular horários livres de um profissional. Filtrado: cancelados não ocupam horário |
| `(EmpresaId, Inicio)` em Agendamentos | Calendário da empresa (dia, semana, mês) |
| `(EmpresaId, ClienteId, Inicio)` em Agendamentos | Histórico do cliente |
| `(EmpresaId, CodigoClienteHash)` único, WHERE `CodigoClienteHash IS NOT NULL` | Abrir o agendamento pelo link do cliente (página pública) |
| `(EmpresaId, Inicio)` em Bloqueios | Bloqueios de um período |
| `(EmpresaId, ProfissionalId, DiaSemana)` em HorariosTrabalho | Grade do profissional num dia da semana |
| `(EmpresaId, Nome)` em Clientes, Serviços e Profissionais | Listagens e busca por nome |
| `NormalizedEmail` único (filtrado `IS NOT NULL`) em Usuarios | Login por e-mail; um e-mail tem uma conta só, em qualquer empresa |
| `Hash` único e `Familia` em TokensRenovacao | Achar o token na renovação; revogar a sessão inteira de uma vez |

## Restrições de integridade

- `CK_Agendamentos_Periodo`: `Fim > Inicio` e `OcupadoAte >= Fim`.
- `CK_Agendamentos_Preco`: preço não negativo.
- `CK_Bloqueios_Periodo`: `Fim > Inicio`.
- Sem exclusão em cascata a partir da empresa, nem de cliente, serviço ou profissional para agendamentos:
  o histórico nunca some por causa de um cadastro removido (cadastros são desativados, não apagados).

## Status do agendamento

| Valor | Status | Ocupa horário |
|---|---|---|
| 0 | Pendente | Sim |
| 1 | Confirmado | Sim |
| 2 | Concluído | Sim |
| 3 | Cancelado | **Não** |
| 4 | Não compareceu | Sim |
