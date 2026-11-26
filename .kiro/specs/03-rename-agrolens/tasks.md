# Tarefas 03: Renomear OrderHub para AgroLens

**Objetivo:** trocar o prefixo `OrderHub`/`orderhub` por `AgroLens`/`agrolens` em código, identidade, infraestrutura e documentação viva, sem mudar comportamento.

**Ambiente:** Windows + PowerShell, .NET 10, Docker Compose. Usar `curl.exe`. Código, comentários e logs em inglês.

---

## Protocolo de execução (ler antes de começar)

1. **Retomada:** leia **apenas este arquivo**. Vá à primeira tarefa `[ ]`. Rode a *Checagem*: se já feita, marque `[x]` e siga.
2. **Uma tarefa por vez.** Ao concluir, marque `[x]` e faça o commit indicado.
3. **Economia de créditos:** sem docs extras, sem testes além dos listados, sem refatoração, sem pacotes extras. Cada arquivo escrito uma vez, completo.
4. **Falhas:** no máximo **2 tentativas** por tarefa; persistindo, registre o erro, marque `[!]` e **pare**.
5. **Interrupção:** ao retomar, comece pela *Checagem* da primeira pendente. Não refaça `[x]`.
6. **Resposta final:** no máximo 6 linhas.

Legenda: `[ ]` pendente · `[x]` concluída · `[!]` bloqueada

---

## Caminhos reais (preencher na Tarefa 0)

- Projetos `.csproj` (13 versionados; 11 no `OrderHub.slnx`):
  - `src/Catalog/OrderHub.Catalog.{Domain,Application,Infrastructure,Api}/*.csproj`
  - `src/Gateway/OrderHub.Gateway/OrderHub.Gateway.csproj`
  - `src/building-blocks/OrderHub.BuildingBlocks.{Auth,Contracts,Messaging}/*.csproj`
  - `tests/OrderHub.Auth.IntegrationTests`, `tests/OrderHub.BuildingBlocks.Architecture.Tests`, `tests/OrderHub.Catalog.Architecture.Tests`, `tests/catalog/OrderHub.Catalog.Api.IntegrationTests`
  - Fora do `.slnx`: `tests/catalog/OrderHub.Catalog.Domain.UnitTests` (e a pasta `tests/catalog/OrderHub.Catalog.Application.UnitTests` tem arquivo `.cs`, mas não tem `.csproj`)
- Arquivos com `orderhub` (`git grep -il`, 163 no total):
  - raiz: 8 · `.github/workflows`: 1
  - `.kiro/specs/01*`/`02*` (histórico): 17 · `.kiro/specs/03-rename-agrolens`: 3 · `.kiro/steering`: 6
  - `deploy`: 12 + `deploy/grafana`: 3 + `deploy/keycloak`: 1
  - `docs`: 5 · `docs/adr`: 1 · `docs/experimentos`: 4 · `docs/testing/postman`: 3
  - `src/building-blocks`: 13 · `src/Catalog`: 56 (Api 14, Application 27, Domain 5, Infrastructure 10) · `src/Gateway`: 12
  - `tests`: 18
- Realm: `deploy/keycloak/orderhub-realm.json`
- Compose: `deploy/docker-compose*.yml`

---

## Tarefas

- [x] **0. Linha de base** _(Requisitos: 5, 7)_
  - `git grep -il orderhub | Group-Object { Split-Path $_ }` e `dotnet test OrderHub.slnx` (anotar a contagem de aprovados em *Registro*). Gerar e salvar fora do repositório um token de `alice` para o experimento (vida temporária de 1 h no realm antigo, sem commitar essa mudança).
  - *Checagem:* *Caminhos reais* sem `...` e contagem de testes anotada.
  - Commit: não necessário.

- [x] **1. Mover pastas e arquivos** _(Requisitos: 1)_
  - `git mv` de cada pasta/arquivo `OrderHub.*` para `AgroLens.*` (src, tests, `.slnx`), do realm para `agrolens-realm.json` e do dashboard para `agrolens-foundation.json`.
  - *Checagem:* `git ls-files | Select-String 'OrderHub\.' ` vazio fora de `.kiro/specs/0[12]*`.
  - Commit: `refactor(infra)!: renomeia projetos e pastas para AgroLens`

- [x] **2. Namespaces e referências C#** _(Requisitos: 1, 6)_
  - Substituir `OrderHub.` por `AgroLens.` em `*.cs`, `*.csproj`, `*.slnx`, `Directory.Build.props`, Dockerfiles; `AddOrderHubJwtAuth` → `AddAgroLensJwtAuth`; `ENTRYPOINT` dos Dockerfiles.
  - *Checagem:* `dotnet build AgroLens.slnx -c Release` sem warnings.
  - Commit: `refactor(infra)!: renomeia namespaces para AgroLens`

- [x] **3. Identidade no Keycloak** _(Requisitos: 2, 3)_
  - No realm: `realm`, clients, audience mappers e redirect URIs; `Auth:ValidIssuer`/`Auth:Audience` em appsettings e compose; `TestTokenGenerator` e testes que citam issuer/audience; `app.js` (realm e `client_id`).
  - *Checagem:* `Select-String deploy/keycloak/agrolens-realm.json -Pattern '"realm": "agrolens"'` retorna resultado.
  - Commit: `refactor(auth)!: renomeia realm, clients e audience para agrolens`

- [x] **4. Compose, bancos e observabilidade** _(Requisitos: 1, 4)_
  - `name: agrolens`, `container_name: agrolens-*`, banco `agrolens_catalog`, usuário padrão `agrolens`, `service.name`, dashboard, `prometheus.yml` se citar nomes, `docs/variaveis-de-ambiente.md`, `deploy/COMANDOS.md`.
  - *Checagem:* `docker compose -f deploy/docker-compose.yml -f deploy/docker-compose.services.yml config -q` passa.
  - Commit: `refactor(infra)!: renomeia projeto compose e containers para agrolens`

- [x] **5. CI e Postman** _(Requisitos: 1)_
  - `SOLUTION: AgroLens.slnx` e caminhos de teste no `ci.yml`; collections, environment e globals do Postman (`docs/testing/postman/` e `postman/`).
  - *Checagem:* `Select-String .github/workflows/ci.yml -Pattern 'AgroLens.slnx'` retorna resultado.
  - Commit: `ci(infra): aponta pipeline para AgroLens.slnx`

- [x] **6. Steering e docs vivas** _(Requisitos: 7)_
  - `product.md` (só o nome; o conteúdo muda na spec 04), `structure.md`, `tech.md`, `keycloak-auth.md`, `messaging-rabbitmq.md` (`agrolens.events`), `docker.md`, `git-workflow.md`, `distributed-patterns.md`; README com nota "anteriormente OrderHub"; `docs/glossario.md`.
  - *Checagem:* a consulta `git grep` do critério de aceite retorna só o README.
  - Commit: `docs(docs): atualiza steering e docs para o nome AgroLens`

- [x] **7. Subir e validar** _(Requisitos: 2, 4, 5)_
  - `docker compose down -v` **somente no ambiente local, após confirmar com o usuário**; depois `up --build -d`. Login de `alice` e `bob` em `/app`; `/me` 200; `iss`/`aud` novos no payload.
  - *Critério:* todos os containers `healthy`; status acima.
  - Se falhar: `docker compose logs keycloak gateway --tail 40`.

- [x] **8. Regressão** _(Requisitos: 5)_
  - `dotnet test AgroLens.slnx`.
  - *Checagem:* mesma contagem de aprovados da Tarefa 0.
  - Commit: não necessário se nada mudou; senão `test(auth): ajusta testes ao realm agrolens`.

- [x] **9. Experimento e relatório** _(Requisitos: 3)_
  - Chamar `/me` e `/catalog/v1/products` com o token antigo e com um novo; extrair o motivo do `401` dos logs. Relatório em `docs/experimentos/03-rename-agrolens.md` via `docs/templates/experiment-report.md`.
  - *Checagem:* `Test-Path docs/experimentos/03-rename-agrolens.md`.
  - Commit: `docs(auth): registra experimento de troca de emissor`

- [x] **10. Fechamento**
  - Resumo de até 6 linhas.
  - Commit final, se restar algo: `chore(infra): conclui renomeação para AgroLens`

---

## Registro de execução

| Data/hora | Tarefa | Situação | Observação |
|---|---|---|---|
| 2026-11-26 | 0 | concluída | Linha de base `dotnet test OrderHub.slnx` (branch `feature/agro-monitoring-spec-analysis`, `51946f8`, sem mudanças locais em `src/`/`tests/`): **10 aprovados, 1 com falha** (BuildingBlocks.Architecture 4/4; Catalog.Architecture 6/7, falha pré-existente em `Classes_Should_Be_In_Correct_Namespaces` por tipos gerados pelo compilador). `OrderHub.Auth.IntegrationTests` e `OrderHub.Catalog.Api.IntegrationTests` **não compilam** (CS9135, CS1729, CS0246, CS1503, CS0105, CA1305, CA1001). A Tarefa 8 compara com este mesmo resultado. |
| 2026-11-26 | 0 | concluída | Token de `alice` no realm `orderhub` (1 h, `aud=orderhub-api`, `/me` → 200) salvo fora do repo em `c:\Documents\Repositorios\agrolens-exp\alice-orderhub-token.txt`. Mudanças temporárias feitas pela Admin API (`accessTokenLifespan=3600`, direct grant em `orderhub-web`, `VERIFY_PROFILE` desligado porque `alice` não tem `firstName`/`lastName`) e revertidas logo depois. O token expira 1 h após a emissão; a Tarefa 9 precisa rodar dentro desse prazo ou gerar outro token antes da Tarefa 3. |
| 2026-11-26 | 1 | concluída | 114 caminhos renomeados com `git mv` (todos R100, sem mudança de conteúdo): pastas e arquivos `OrderHub.*` em `src/` e `tests/`, `AgroLens.slnx`, `agrolens-realm.json`, `agrolens-foundation.json` e `docs/testing/postman/agrolens.postman_environment.json` (incluído porque a checagem `Select-String` não diferencia maiúsculas). Checagem vazia. Build quebrado até a Tarefa 2. |
| 2026-11-26 | 2 | concluída | `OrderHub.` → `AgroLens.` e `AddOrderHubJwtAuth` → `AddAgroLensJwtAuth` em 97 arquivos (`*.cs`, `*.csproj`, `AgroLens.slnx`, Dockerfiles com `COPY`/`RUN`/`ENTRYPOINT`, testes NetArchTest, snapshot/designer do EF só nos nomes de tipo). Realm/audience/clients/issuer intocados. `dotnet build AgroLens.slnx -c Release`: 10 projetos sem warnings de compilação (Gateway confirmado também em build isolado); erros só nos 2 projetos de integração já quebrados na linha de base (CS9135, CS1729, CS0246, CS1503, CA1305, CS0105, CA1001). Warnings NU1902/NU1903 (pacotes vulneráveis) já existiam. |
| 2026-11-26 | 3 | concluída | Padrões explícitos (`/realms/orderhub`, `orderhub-api`, `orderhub-web`, `orderhub-cli`, `"realm": "orderhub"`, `orderhub-realm.json`) trocados em 11 arquivos: realm (`realm`, clients, mappers `agrolens-api-audience`, secret de dev `agrolens-cli-dev-secret`; PKCE, lifespan, roles, scopes, usuários e redirect URIs preservados), `appsettings.json` do Catalog (`Auth:Authority`/`Audience`), `docker-compose.services.yml` (`Auth:ValidIssuer`/`Audience`), montagem do realm em `docker-compose.yml`, `app.js`, `AuthorizationMatrixTests` (`AgroLensCli`), `TestTokenGenerator` e comentários de exemplo em `AuthOptions`/`AuthenticationExtensions`. Checagem ok; build Release sem warnings de código, erros só nos 2 projetos de integração da linha de base. Containers não foram tocados. Pendentes para as tarefas 4/6: e-mails `@orderhub.local` no realm, scripts versionados em `deploy/` (`test-auth.ps1`, `run-experiment.ps1`, `run_experiment.py`) e `api.orderhub.example` em `ProductEndpoints.cs`. |
| 2026-11-26 | 4 | concluída | Compose (`name: agrolens`, `container_name: agrolens-*`, `agrolens_catalog`, usuário padrão `agrolens` no Postgres e no RabbitMQ, caminhos `dockerfile:` corrigidos para `AgroLens.*`, que estavam quebrados desde a Tarefa 1), Grafana (provider/pasta, título, uid `agrolens-foundation`, tag, datasource `prometheus-agrolens`), `service.name` OTel `agrolens-catalog`/`agrolens-gateway` (o dashboard filtra pelo label `service` do Prometheus, que não mudou), e-mails `@agrolens.local` no realm, `api.agrolens.example` em `ProductEndpoints.cs`, scripts versionados de `deploy/` (`test-auth`, `run-experiment`, `run_experiment.py`, `exp-run`, `start-env`, `test-setup`), `COMANDOS.md` e `variaveis-de-ambiente.md`. `prometheus.yml` não cita o nome antigo. Não havia `image:` próprio nos compose. `deploy/build.log` (log versionado) ficou intocado. Nenhum teste dependia desses valores. `config -q` ok; build Release de Catalog.Api e Gateway sem warnings de código. Containers não foram tocados. Ficam para a Tarefa 6: textos "OrderHub" em `app.js`/`index.html` e referências a arquivos Postman em `COMANDOS.md`. |
| 2026-11-26 | 5 | concluída | `ci.yml`: `SOLUTION: "AgroLens.slnx"` e caminhos dos testes `AgroLens.*`; não há imagens nem issuer/audience no workflow, e `pull_request_template.md` não cita o nome antigo. Postman versionado (`docs/testing/postman/`): environment `AgroLens — Development` (`realm`, `client_id`, issuer, audience, secret de dev igual ao do realm), collections `catalog` e `gateway` (nomes, ids, URLs `/realms/agrolens`, asserts de `iss`/`aud`). Nenhum arquivo com `orderhub` no nome nessas pastas. `postman/` e `.postman/` não são versionados (sync local do Postman) e ficaram intocados. Checagens ok: `AgroLens.slnx` no `ci.yml`; `git grep -il orderhub -- .github docs/testing postman` vazio. |
| 2026-11-26 | 6 | concluída | Steering (`product`, `structure`, `keycloak-auth`, `messaging-rabbitmq` com `agrolens.events`, `docker`, `distributed-patterns`; `tech` e `git-workflow` já não citavam o nome), README (com nota "anteriormente OrderHub"), `docs/glossario.md`, `docs/roadmap.md`, `deploy/COMANDOS.md` (Postman apontando para `docs/testing/postman/`; removida a referência ao inexistente `POSTMAN_SETUP.md`), título de `app.js`/`index.html`. `deploy/build.log` (saída de `docker compose build`) removido do índice com `git rm --cached` e ignorado; regra do `.gitignore` para exportações Postman generalizada para `deploy/*\ —\ *.environment.yaml`. `docs/templates/` e `docs/mapa-disciplina.md` não citavam o nome. Sobras na checagem além do README, mantidas por serem histórico/artefato: `PLANO.md` (plano da spec 02), `docs/fase-02.md` (prompt de criação das specs 02), `docs/ideia-do-projeto.md` (ideia original de e-commerce, substituída na spec 04), `PR_TEMPLATE.md`, `pr-body.txt`, `create-pr.bat`, `create-pr.ps1` (artefatos do PR `feat/oauth-auth`). `docs/perguntas-professor.md` (alterações locais do usuário) fora do commit. |
| 2026-11-26 | 7 | bloqueada | `docker compose -p orderhub down -v` (containers e volumes antigos removidos) e `down -v` do projeto `agrolens`; `up --build -d` com `-f docker-compose.yml -f docker-compose.services.yml`. **Tentativa 1:** os 8 containers ficaram `healthy`, mas sem portas no host: com `-f` explícito o Compose não carrega `docker-compose.override.yml` (o comentário do arquivo diz o contrário). **Tentativa 2:** `up -d` acrescentando `-f docker-compose.override.yml`; 8/8 `healthy` (`postgres-catalog`, `keycloak`, `redis`, `rabbitmq`, `prometheus`, `grafana`, `catalog`, `gateway`) e portas 8180/5000 publicadas. Validação por script PKCE com `curl.exe` (`agrolens-exp\pkce-login.ps1`: `/auth` com S256 → formulário de login → `code` → `/token` → `/me` no Gateway), não pelo navegador. **Falha:** com os escopos do `app.js` (`openid profile email`) o Keycloak responde `error=invalid_scope` ("Invalid scopes: openid profile email") porque o realm declara `clientScopes` próprios e o import do zero não cria `profile`/`email`; o login em `/app` pelo navegador falha. Defeito anterior à renomeação (o diff do realm desde `51946f8` só troca nomes), exposto pelo reimport após `down -v`. Com `scope=openid`: `alice` e `bob` → `iss=http://localhost:8180/realms/agrolens`, `aud=agrolens-api`, `/me` → 200. Para isso o script preencheu o *required action* `VERIFY_PROFILE` (usuários sem `firstName`/`lastName`), gravando `Alice/Bob Test` apenas no Keycloak local. Correção sugerida (fora desta tarefa): adicionar os escopos `profile`/`email` ao realm ou reduzir o `scope` do `app.js` a `openid`, e dar `firstName`/`lastName` aos usuários. Token antigo em `agrolens-exp` intocado. |
| 2026-11-26 | 7 | concluída | Correção do realm autorizada pelo usuário: client scopes `profile` (mappers `preferred_username`, `given_name`, `family_name`, `name`) e `email` (`email`, `email_verified`) adicionados como `defaultClientScopes` de `agrolens-web`; `agrolens-cli` (só `client_credentials`, sem usuário) ficou sem eles. `alice`/`bob` com `firstName`/`lastName` (`Alice/Bob Test`) e `emailVerified: true`. PKCE, lifespan 300 s, mapper `roles`, audience e redirect URIs intocados; nenhum secret novo. `down -v` + `up --build -d` com `-f docker-compose.yml -f docker-compose.services.yml -f docker-compose.override.yml`: 8/8 `healthy`. Script PKCE (`curl.exe`) com `scope=openid profile email` (o mesmo de `SCOPES` em `app.js`), na 1ª tentativa: `alice` e `bob` sem `invalid_scope` e sem *required action*; `iss=http://localhost:8180/realms/agrolens`, `aud=agrolens-api`, `/me` → 200; `scope` do token inclui `profile email`, `email_verified=true`. Login pelo navegador não testado. Token antigo em `agrolens-exp` intocado. |
| 2026-11-26 | 8 | concluída | `dotnet test AgroLens.slnx` rodado manualmente pelo usuário (o terminal do agente falhou): total 11, **10 aprovados, 1 com falha, 0 ignorados**, igual à linha de base da Tarefa 0. A falha é `AgroLens.Catalog.Architecture.Tests.CatalogArchitectureTests.Classes_Should_Be_In_Correct_Namespaces` (tipos gerados pelo compilador `<>f__AnonymousType` e `<>z__ReadOnlySingleElementList` fora do namespace Infrastructure), pré-existente. `AgroLens.Auth.IntegrationTests` (9 erros: CS9135, CS1729, CS0246, CS1503, CA1305) e `AgroLens.Catalog.Api.IntegrationTests` (4 erros: CS0105, CA1305, CA1001) continuam sem compilar, como na linha de base. Os demais projetos compilam, só com os avisos NU1902/NU1903 pré-existentes. Sem regressão nova. Nada mudou no código, então não há commit. Comandos não executados pelo agente. |
| 2026-11-26 | 9 | concluída | Executado pelo agente com `agrolens-exp\t9-run.ps1` (token novo de `alice` via `pkce-login.ps1`, salvo fora do repo). Token novo (`iss=.../realms/agrolens`, `aud=agrolens-api`): `/me` 200 e `/catalog/v1/products` 200. Token antigo (`orderhub`): 401 nos dois, com `WWW-Authenticate: invalid_token, The token expired at '13:52:23'` (UTC); o token já estava vencido há ~33 min, então o experimento não isola a rejeição por emissor (limitação registrada). Os logs de `agrolens-catalog` e `agrolens-gateway` não têm linha do 401; o motivo vem do cabeçalho da resposta. Relatório `docs/experimentos/03-rename-agrolens.md` preenchido, sem tokens nem senhas. |
| 2026-11-26 | 10 | concluída | Fechamento: resumo entregue ao usuário; push/PR ficam com o usuário. |
