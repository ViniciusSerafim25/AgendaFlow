# AgendaFlow

Plataforma SaaS de gestão de agendamentos para empresas que atendem com horário marcado: clínicas veterinárias,
salões de beleza, barbearias, consultórios e estúdios de estética.

Cada empresa gerencia serviços, profissionais, horários e clientes num só lugar, e ganha uma **página pública**
(`/empresa/nome-da-empresa`) onde os clientes agendam sozinhos, sem login, sem conflito de horários.

> Projeto de portfólio full stack, em desenvolvimento por etapas.

## Stack

| Camada | Tecnologia |
|---|---|
| Backend | C# / .NET 10, ASP.NET Core (Minimal APIs), Entity Framework Core, FluentValidation, OpenAPI/Swagger |
| Autenticação | ASP.NET Core Identity + JWT |
| Banco | SQL Server |
| Frontend | Next.js, React, TypeScript, Tailwind CSS, React Hook Form, Zod |
| Testes | xUnit v3, Testcontainers (SQL Server real), WebApplicationFactory |
| Infra | Docker Compose, Caddy, Mailpit, GitHub Actions, Playwright |

## Arquitetura

```
AgendaFlow/
├── backend/
│   ├── AgendaFlow.Domain/          entidades e regras de negócio (sem dependências)
│   ├── AgendaFlow.Application/     casos de uso, DTOs, validações, interfaces   → Domain
│   ├── AgendaFlow.Infrastructure/  EF Core + SQL Server, Identity                → Application
│   ├── AgendaFlow.Api/             endpoints, autenticação, OpenAPI              → Application, Infrastructure
│   └── tests/
│       ├── AgendaFlow.UnitTests/         regras do Domain
│       └── AgendaFlow.IntegrationTests/  API + SQL Server em container
├── frontend/agendaflow-web/        Next.js: painel (etapa 4), página pública (etapa 7)
└── docs/
    ├── architecture/decisoes.md    por que cada escolha foi feita
    └── database/modelo.md          tabelas, índices e diagrama
```

Destaques:

- **Multiempresa com isolamento em duas camadas:** filtro global do EF Core (leitura), conferência na gravação e
  chaves estrangeiras compostas no banco. Uma empresa nunca vê nem grava dados de outra, e há testes provando isso.
- **Agenda sem conflitos, inclusive sob concorrência:** trava por profissional (`sp_getapplock`) na transação que
  confere e grava o horário; índice filtrado para a conferência ser rápida.
- **Erros previsíveis:** formato inválido → 400 por campo, regra de negócio → 422, conflito → 409, outra empresa → 404.
  Nenhum pedido malformado vira 500, e há testes para isso.
- **Histórico confiável:** preço e duração são copiados no agendamento; datas em UTC com o fuso de cada empresa.

Detalhes e alternativas descartadas em [`docs/architecture/decisoes.md`](docs/architecture/decisoes.md).

## Rodar com Docker (tudo junto, como em produção)

Requisito: Docker. Sobe banco, API, site, proxy e uma caixa de e-mail local, só nesta máquina.

```bash
cp .env.exemplo .env      # e troque a senha do banco e a chave do JWT
docker compose up -d --build
```

- **Site: http://localhost:8080** (o Caddy manda `/api` para a API e o resto para o site)
- **E-mails: http://localhost:8025** (Mailpit: convites e redefinições de senha chegam aqui, ninguém recebe de verdade)
- Parar: `docker compose down` (os dados ficam no volume; `docker compose down -v` apaga tudo)

### Dados de exemplo

Opcional, para ver o painel com números. Cria a **Barbearia Exemplo** com serviços, dois profissionais, clientes e
agenda de seis semanas atrás até duas à frente. Só roda quando pedido, e não faz nada se ela já existir.

```bash
docker compose run --rm api dados-de-exemplo
```

| Acesso | E-mail | Senha |
|---|---|---|
| Dono | `dono@exemplo.dev` | `exemplo123` |
| Recepção | `recepcao@exemplo.dev` | `exemplo123` |

Página pública: http://localhost:8080/empresa/barbearia-exemplo

## Rodar localmente (desenvolvimento)

Requisitos: .NET SDK 10 ou mais novo, Node.js 22 ou mais novo, Docker.

```bash
# 1. Banco (SQL Server 2025 em localhost:14333; fica rodando)
docker compose -f docker-compose.dev.yml up -d

# 2. Chave de assinatura do JWT (uma vez por máquina; fica fora do repositório)
dotnet user-secrets set "Jwt:Chave" "$(openssl rand -base64 48)" --project backend/AgendaFlow.Api

# 3. API (aplica as migrations sozinha em desenvolvimento)
dotnet run --project backend/AgendaFlow.Api

# 4. Frontend, em outro terminal
cd frontend/agendaflow-web
npm install
npm run dev
```

- **Painel: http://localhost:3100** (porta 3100 para não colidir com outros projetos na 3000; `/api` é repassado para a API)
- Swagger: http://localhost:5180/swagger (cadastre-se em `POST /api/auth/cadastro` e use o `tokenAcesso` no botão *Authorize*)
- Health check: http://localhost:5180/api/health
- E-mails (convite, redefinição de senha) aparecem no log da API; no Docker, no Mailpit.

### Testes

```bash
dotnet test --solution AgendaFlow.slnx
```

Os testes de integração sobem um SQL Server descartável sozinhos (precisam do Docker rodando).

Frontend (em `frontend/agendaflow-web`):

```bash
npm run lint && npm run tipos && npm test   # lint, tipos e testes de unidade (Vitest)
npx playwright install chromium            # uma vez
npm run e2e                                # ponta a ponta: sobe API e Next sozinho (precisa do banco de dev rodando)
```

### Nova migration

```bash
dotnet tool restore
dotnet ef migrations add NomeDaMudanca --project backend/AgendaFlow.Infrastructure --startup-project backend/AgendaFlow.Infrastructure --output-dir Persistencia/Migrations
```

> Em pastas sincronizadas pelo OneDrive, o SDK 11 recusa o `dotnet-tools.json` ("veio de outro computador").
> Alternativa sem o manifesto: `dotnet dnx dotnet-ef@10.0.16 --yes migrations add ...` com os mesmos argumentos.

## Etapas

- [x] 1. Fundação: solução em camadas, modelo de dados, primeira migration, OpenAPI, testes, CI
- [x] 2. Autenticação e empresa: cadastro, login (JWT), recuperação de senha, isolamento por empresa
- [x] 3. Cadastros: clientes, serviços, profissionais (API + validação)
- [x] 4. Frontend do painel: layout, login, telas de cadastro
- [x] 5. Disponibilidade e agendamentos: grade, bloqueios, horários livres, conflito
- [x] 6. Calendário: dia, semana e mês
- [x] 7. Página pública de agendamento
- [x] 8. Dashboard e configurações
- [x] 9. Docker Compose local como em produção, e-mail (Mailpit), dados de exemplo, Playwright no CI
