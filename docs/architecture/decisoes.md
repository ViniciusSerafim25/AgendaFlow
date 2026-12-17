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
     volta: o padrão é negar. Fluxos sem login (página pública) não desligam o filtro:
     a empresa vem do endereço (`/empresa/{slug}`), ver decisão 16.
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

**Decisão (implementada na etapa 5).** Transação + `sp_getapplock` com a chave do profissional: pedidos para o *mesmo* profissional
entram em fila; para profissionais diferentes, seguem em paralelo. Dentro da trava, a disponibilidade é conferida de
novo e só então o agendamento é gravado. O índice filtrado `IX_Agendamentos_Ocupacao` (sem os cancelados) torna essa
conferência barata.

Edições simultâneas do *mesmo* agendamento usam concorrência otimista (`rowversion`): quem grava por último recebe 409.

Pedidos para mais de um profissional (remarcar trocando de profissional) pegam as travas sempre em ordem de id, para
duas remarcações cruzadas não se esperarem para sempre. Como a conexão usa `EnableRetryOnFailure`, a transação roda
dentro da estratégia de execução do EF (`CreateExecutionStrategy`). O teste de integração dispara 10 pedidos
simultâneos para o mesmo horário e exige exatamente 1 marcado e 9 respostas 409.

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

---

## 11. Autenticação: JWT curto + token de renovação em cookie

**Onde fica cada parte:** contratos (DTOs) e validações em `Application/Autenticacao`; o fluxo em si
(`ServicoAutenticacao`) em `Infrastructure/Identidade`, porque depende do ASP.NET Core Identity (`UserManager`,
hash de senha, travamento, tokens de redefinição). Os endpoints só traduzem HTTP ↔ serviço.

**Tokens:**

- **Acesso:** JWT HS256 de 15 minutos com `sub`, `email`, `nome`, `empresa_id` e `papel`. Vai no cabeçalho
  `Authorization: Bearer`; o frontend guarda só em memória. A empresa do usuário vem daqui (decisão 1).
- **Renovação:** 32 bytes aleatórios, válidos por 7 dias, entregues num cookie `HttpOnly`, `SameSite=Strict`,
  restrito a `/api/auth` (JavaScript não lê, outros sites não enviam). No banco fica só o **hash SHA-256**:
  um vazamento da tabela não abre sessões.
- **Rotação com detecção de reuso:** cada renovação marca o token como usado (num `UPDATE` atômico, então duas
  renovações simultâneas com o mesmo token não passam ambas) e emite outro da mesma *família*. Se um token já
  usado aparece de novo, alguém tem uma cópia: a família inteira é revogada e a pessoa precisa entrar de novo.

**Proteções:**

- Senha errada e e-mail inexistente dão a mesma resposta, e o e-mail inexistente também calcula um hash
  (tempo parecido), para não revelar quem tem conta. "Esqueci a senha" responde igual com ou sem conta.
- 5 senhas erradas travam a conta por 15 minutos; limite de tentativas por IP nas rotas de conta (`Limites:AuthPorMinuto`).
- Toda rota exige login por padrão (política de fallback); as públicas são marcadas uma a uma.
- Redefinição de senha: link de uso único válido por 2 horas, com o token no fragmento (`#`) da URL, que não vai
  para logs de servidor nem cabeçalho `Referer`. Ao redefinir, todas as sessões do usuário são revogadas.

**Limitações conhecidas (aceitas):**

- Um token de acesso já emitido continua válido até vencer (no máximo 15 min), mesmo depois de sair ou redefinir
  a senha. É o custo de não consultar o banco a cada requisição.
- As chaves do Data Protection (que assinam o link de redefinição) ficam no banco, na tabela `DataProtectionKeys`
  (decisão 18), para os links valerem depois de reiniciar a API.
- A chave do JWT nunca vai para o repositório: `user-secrets` em desenvolvimento, variável de ambiente em produção.

---

## 12. Cadastros: casos de uso na Application, regras nas entidades

**Onde fica cada coisa:** `ServicoClientes`, `ServicoServicos` e `ServicoProfissionais` ficam em `Application`
e usam `IAppDbContext` direto (decisão 4). São classes concretas, sem interface: só existe uma implementação e os
testes de integração as exercitam pela API.

**Três níveis de erro, cada um com seu status:**

| Quem confere | O quê | Resposta |
|---|---|---|
| Validador (FluentValidation) | Formato do pedido: campo obrigatório, tamanho, e-mail, telefone, dia da semana | 400 com erros por campo |
| Entidade do Domain | Regra de negócio: duração de 5 em 5, preço com 2 casas, faixas sem sobreposição | 422 com a mensagem |
| Caso de uso / banco | Estado atual: telefone já usado, cliente com agendamento, registro inexistente | 409 / 404 |

O validador reaproveita funções do Domain (ex.: `Telefone.EhValido`) em vez de repetir a regra. Os índices únicos e
as chaves estrangeiras do banco são a última barreira: se duas gravações simultâneas passarem pela conferência,
o tratador de erros transforma a recusa do banco em 409, não em 500.

**Apagar ou desativar:**

- Serviço e profissional são **desativados**, nunca apagados: agendamentos antigos apontam para eles.
- Cliente pode ser **apagado** enquanto não tiver agendamento (cadastro por engano é comum). Com agendamento, 409.

**Outra empresa = não existe.** Um id de outra empresa responde 404, igual a um id inexistente, tanto na leitura
quanto na alteração. Não há como descobrir se o registro existe em outro lugar.

**Permissões:** clientes são do dia a dia da recepção (dono e recepção alteram). Serviços e profissionais definem
preço e agenda, então só o dono altera; a recepção consulta.

**Concorrência nos cadastros:** quem salvar por último vence. O controle otimista (`rowversion`) fica nos
agendamentos (etapa 5), onde uma gravação perdida causa dano real.

---

## 13. Frontend do painel: renderizado no navegador, mesma origem que a API

**Mesma origem.** O navegador fala só com o Next; `/api/*` é repassado para a API .NET (`rewrites` em
desenvolvimento, o proxy em produção). Isso faz o cookie de renovação (`SameSite=Strict`, `Path=/api/auth`)
funcionar sem CORS e sem expor a API em outro domínio.

**Token só em memória.** O token de acesso vive numa variável do módulo `lib/api/cliente.ts`, nunca em
`localStorage`. Ao abrir ou recarregar o painel, a sessão é recuperada pelo cookie HttpOnly (`/api/auth/renovar`).
Quando um pedido volta 401, o cliente HTTP renova **uma vez**, mesmo com vários pedidos falhando juntos (o token de
renovação é de uso único: duas renovações paralelas seriam tratadas como reuso e derrubariam a sessão), e repete.

**Painel no navegador, páginas de conta pré-renderizadas.** O servidor do Next não tem o token, então as telas do
painel renderizam só no navegador (`use(browser())`). A proteção fica em cada página (`TelaDoPainel`), não no
layout: com Cache Components, o layout precisa sempre renderizar as telas para o Next validar a navegação
instantânea. Login, cadastro e a página inicial são HTML estático.

**Navegação com Activity.** O Next 16 mantém telas visitadas montadas e escondidas. Por isso modais fecham ao
esconder a tela, ids vêm de `useId` (nada de id fixo que colida com uma tela escondida) e os testes procuram só
elementos visíveis.

**Formulários.** React Hook Form + Zod conferem o formato enquanto a pessoa digita; a API continua decidindo.
Erros 400 da API vão para os campos, 409/422 viram a mensagem do formulário. Formulários de conta usam
`method="post"` e só habilitam o botão depois de o React assumir a página: um envio antes disso iria pelo GET
nativo e colocaria a senha na URL.

**Dados.** TanStack Query para cache, carregamento e atualização das listas depois de salvar. Componentes de
interface próprios (botão, campos, modal com `<dialog>`, avisos), sem biblioteca de UI.

**Testes.** Vitest + Testing Library para a lógica (cliente HTTP, máscaras, grade) e o editor da grade;
Playwright ponta a ponta contra API e banco de verdade. No CI: lint, tipos, Vitest, build e,
desde a etapa 9, o Playwright (decisão 18).

---

## 14. Agenda: horário local na API, regra de disponibilidade num lugar só

**Horário local na API.** Pedidos e respostas da agenda falam no fuso da empresa, sem deslocamento
(`"2026-12-21T14:30"`); o banco guarda UTC (decisão 5). A tela não precisa saber o fuso nem fazer contas, e um
horário com `Z` ou `-03:00` é recusado (400) para não haver dúvida sobre o que foi pedido. A resposta traz também
`inicioUtc`. Na troca de horário de verão, um horário que não existe é recusado e um horário que acontece duas vezes
fica com a primeira ocorrência.

**Uma calculadora pura no Domain.** `CalculadoraDisponibilidade` responde as duas perguntas da agenda: "quais
horários estão livres?" (lista de 15 em 15 min) e "este horário serve?" (ao marcar e remarcar). As duas usam a mesma
conferência, então a lista nunca oferece um horário que a marcação recusaria. Ela não acessa o banco: recebe a grade,
os bloqueios e os horários ocupados, o que permite testar fuso, horário de verão e intervalos em testes de unidade.
As regras que mudam entre o painel e a futura página pública (antecedência, janela, tolerância para o passado,
exigir a grade) chegam como `RegrasDeMarcacao`.

**O que cabe onde.** A duração do serviço precisa caber numa faixa da grade; o intervalo depois do atendimento
(limpeza, preparo) pode passar do fim do expediente, mas não pode encostar em outro agendamento ou bloqueio.

**Regras do painel.** Quem marca pelo painel é a equipe: o agendamento já nasce confirmado, não há antecedência
mínima nem janela máxima, e dá para lançar algo que começou há até 30 minutos. O "encaixe" permite marcar fora da
grade, nunca por cima de outro agendamento ou de um bloqueio.

**Bloqueios.** Podem ser criados por cima de agendamentos existentes (folga de última hora, por exemplo). Nada é
cancelado sozinho: a resposta lista os agendamentos afetados para a recepção avisar os clientes.

**409 ou 422.** Horário ocupado ou bloqueado é conflito (409): outra pessoa chegou antes, e escolher outro horário
resolve. Fora do expediente, no passado, serviço inativo ou que o profissional não faz é regra de negócio (422).
Versão desatualizada (`versao`, a `rowversion`) também é 409.

---

## 15. Calendário do painel: horário da empresa, estado no endereço

**Sem fuso do navegador.** A API entrega horários locais da empresa (decisão 14), e a tela os trata como texto:
`"2026-12-21T14:30:00"` vira "14:30" e uma posição em minutos, sem passar pelo `Date` do navegador. Um computador
em outro fuso (viagem, recepção remota) mostra os mesmos horários da empresa. "Hoje" e a linha da hora atual vêm do
fuso da empresa (`empresa.fusoHorario` na sessão), calculados com `Intl`. As contas de calendário (semana de
segunda a domingo, mês em semanas inteiras, navegação, sobreposição) ficam em `lib/agenda.ts`, funções puras com
testes de unidade.

**Estado no endereço.** Visão, data, profissional e "mostrar cancelados" ficam na URL
(`/painel/agenda?visao=semana&data=2026-12-21`). Recarregar, voltar no navegador e mandar o link para outra pessoa
mostram a mesma tela.

**Uma regra só, também na tela.** Os horários oferecidos ao marcar e remarcar vêm de `/api/disponibilidade`; a tela
não recalcula expediente, intervalo ou conflito. O clique num espaço vazio só sugere um horário, que vale se estiver
na lista. Quando outra pessoa marca antes (409), a mensagem aparece e agenda e horários são recarregados.

**Atualização.** A agenda é recarregada a cada minuto e ao voltar para a janela (TanStack Query). Tempo real
(SignalR) não compensa por enquanto: o conflito é resolvido no servidor de qualquer forma.

**Sem biblioteca de calendário.** Uma grade de horas (CSS e posicionamento absoluto) serve as visões dia (uma
coluna por profissional) e semana (uma coluna por dia); o mês é uma grade de 7 colunas. Agendamentos sobrepostos
ficam lado a lado; o intervalo depois do atendimento aparece como uma faixa cinza abaixo do cartão.

---

## 16. Página pública: empresa pelo endereço, cliente pelo telefone, link secreto

**Empresa pelo endereço.** As rotas `/api/publico/{slug}` passam por um filtro que acha a empresa pelo slug e a
coloca no contexto da requisição. A "empresa atual" usa esse valor antes do token, então o filtro global, a trava
de gravação entre empresas e a trava de agenda funcionam sem mudança e sem `IgnoreQueryFilters()`. Um dono logado
que abre a página de outra empresa vê e marca na outra empresa, nunca na sua. Slug desconhecido: 404.

**Uma regra só.** Os dias e horários livres saem da mesma `CalculadoraDisponibilidade` do painel, com
`RegrasDeMarcacao.PaginaPublica`: antecedência mínima e janela de dias da empresa valem só para o cliente. A
marcação usa a mesma trava por profissional; dois pedidos no mesmo horário: um vence, o outro recebe 409.

**"Qualquer profissional".** O servidor trava todos os candidatos e escolhe o livre com menos agendamentos no dia
(empate: ordem do cadastro). A tela não escolhe; mostra a união dos horários livres.

**Cliente pelo telefone, sem login.** O telefone (só dígitos) identifica o cliente da empresa. Cliente que já existe
não é alterado por quem preenche o formulário, e nenhuma resposta pública traz dados de cliente: digitar o
telefone de outra pessoa não revela nada.

**Link secreto em vez de conta.** Cada marcação gera um código aleatório (18 bytes, base64url, 24 caracteres) que vai
no link `/empresa/{slug}/agendamento/{codigo}`. O banco guarda só o SHA-256 (`CodigoClienteHash`, índice único por
empresa): um vazamento do banco não dá acesso aos links. Com o link o cliente vê o agendamento e pode cancelar até a
antecedência mínima antes do início; depois disso, fala com a empresa. Código errado ou de outra empresa: 404.

**Abuso.** Limite por IP: 10 marcações/cancelamentos e 120 consultas por minuto (configuráveis). A vitrine é lida
pelo servidor do Next (renderizada no servidor para SEO e link compartilhado), por isso fica fora do limite. Atrás
do proxy, a API lê o IP real só do Caddy (decisão 18). Captcha e e-mail de confirmação para o cliente ficam para
quando o sistema for publicado.

---

## 17. Início, configurações e equipe: quem vê o quê, convite por link, acesso desativado

**Dinheiro só para o dono.** O Início mostra para todos o que a equipe precisa no dia: os atendimentos de hoje e os
pedidos esperando confirmação, com o botão de confirmar ali mesmo. Os números do mês (faturamento, faltas,
atendimentos por profissional, serviços mais procurados) são do dono: a rota `/api/dashboard/mes` exige a política
de dono, e a tela não oferece para a recepção. Esconder no menu é conveniência; quem decide é a API (403).

**As contas ficam no banco, a regra fica num lugar só.** O mês segue o fuso da empresa (28/02 às 23:30 em São Paulo
conta em fevereiro, mesmo já sendo março em UTC). A consulta agrupa por estado e origem no SQL Server (índice
`(EmpresaId, Inicio)`), e uma função pura (`Indicadores.Somar`, com testes de unidade) diz o que é "realizado"
(concluídos), "a receber" (pendentes e confirmados) e o que entra no total. O preço é o copiado na marcação: mudar o
preço do serviço não reescreve o passado.

**Configurações com versão.** `Empresas` ganhou `rowversion`: salvar com a versão antiga (outra aba, outra pessoa)
dá 409, e a tela oferece recarregar. Endereço da página (slug) e fuso ficam só leitura: trocar o slug quebraria os
links já divulgados e os links de cancelamento dos clientes; trocar o fuso moveria na tela todos os horários já
marcados (o banco guarda UTC). Os dois pedem um tratamento próprio (redirecionar o slug antigo, decidir o que fazer
com a agenda) que não compensa agora.

**Convite por link, sem o dono saber a senha.** O dono informa nome, e-mail e papel; o usuário é criado sem senha e
a API devolve um link (`/convite#email=...&token=...`) para o dono mandar por WhatsApp. O mesmo link vai por e-mail
(SMTP quando configurado; ver decisão 18). O token é do Identity, com provedor próprio para valer 3 dias (o de
redefinir senha vale 2 horas) e uma vez só: criar a senha troca o security stamp. "Novo link" troca o stamp antes de
gerar outro, invalidando o anterior. Como o código vai depois do `#`, não aparece em log de servidor nenhum.

**Desativar em vez de apagar.** `Usuarios.DesativadoEm` corta o acesso: não entra, não renova a sessão, não recebe
link de redefinir senha, e as sessões abertas são revogadas na hora (o token de acesso já emitido vale no máximo
15 minutos). Campo próprio, e não o bloqueio do Identity, porque redefinir a senha destrava o bloqueio e reativaria
a conta. Ninguém desativa a si mesmo, e a empresa sempre fica com um dono ativo. "Desativado" só aparece para quem
acerta a senha: com a senha errada a mensagem é a de sempre, e não dá para descobrir quais contas existem.

**Trocar a própria senha** confere a atual e encerra as outras sessões do usuário; a do navegador em uso continua (o
endpoint mora em `/api/auth`, onde o cookie de renovação chega e diz qual sessão manter).

## 18. Rodar como em produção, só nesta máquina

**Um comando, os mesmos binários de produção.** `docker compose up -d --build` sobe SQL Server, API
(`ASPNETCORE_ENVIRONMENT=Production`), site (Next compilado, modo standalone), Caddy e Mailpit. Serve para testar o
sistema inteiro como ele rodaria de verdade, sem `dotnet run` nem `next dev`. Publicar na internet (servidor,
domínio, HTTPS, Azure SQL, provedor de e-mail) ficou fora de escopo por decisão: as portas só abrem em `127.0.0.1`.
O Compose tem nome próprio (`agendaflow-local`) e volume próprio, para não tocar no banco de desenvolvimento.

**Caddy na frente, e não o Next repassando /api.** O repasse do Next não informa o IP do visitante, e repassa o
`X-Forwarded-For` que o próprio visitante inventar. Os limites por IP (login, página pública) precisam do IP real.
O Caddy manda `/api` direto para a API, descarta o cabeçalho recebido e grava o IP de quem conectou. A API só lê
esse cabeçalho de quem está em `Proxy:RedesConfiaveis` (o IP fixo do Caddy na rede do Compose); sem essa
configuração (desenvolvimento, testes), ignora o cabeçalho. Conferido à mão: forjar o cabeçalho não escapa do limite,
e outro IP real não é bloqueado junto.

**Chaves do Data Protection no banco.** Os tokens dos links de convite e de redefinir senha são protegidos por essas
chaves. Guardadas dentro do container, sumiriam a cada nova imagem e todo link enviado deixaria de valer. Com
`PersistKeysToDbContext`, vivem na tabela `DataProtectionKeys`, junto com o resto dos dados. Ficam sem criptografia
própria (o aviso aparece no log): aceitável para um ambiente local; publicado, o certo é protegê-las com um
certificado ou um cofre de chaves.

**E-mail por SMTP, Mailpit para ver.** Com `Email:Smtp:Host` configurado, a API envia por SMTP (MailKit); sem ele,
continua escrevendo no log. Falha de envio vira log de erro e não derruba o pedido: o link do convite também aparece
na tela. No Compose, o SMTP é o Mailpit, uma caixa de entrada local (http://localhost:8025) que recebe tudo e não
entrega a ninguém.

**Segredos no `.env`.** A senha do SQL Server e a chave do JWT vêm de um `.env` fora do Git; o `.env.exemplo`
versionado diz o que preencher. O Compose recusa subir sem os dois.

**Dados de exemplo só quando pedidos.** `docker compose run --rm api dados-de-exemplo` cria uma barbearia com dois
profissionais, clientes e oito semanas de agenda, para ver o painel com números. Não roda pelas migrations nem ao
iniciar (dado inventado não pode aparecer sozinho num banco de verdade), não mexe em mais nada e não faz nada se a
empresa de exemplo já existir. A agenda é sorteada com semente fixa e respeita as mesmas regras do domínio
(construtores e transições de estado), com um teste de integração entrando com os dois logins.

**Ponta a ponta no CI.** O Playwright roda a cada push contra a API e o site de verdade, com o SQL Server num service
container. No CI o site roda compilado (`npm start`), que não compila páginas na primeira visita como o `next dev`.
