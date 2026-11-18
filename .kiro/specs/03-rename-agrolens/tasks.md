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

- Projetos `.csproj`: `...`
- Arquivos com `orderhub` (contagem por pasta): `...`
- Realm: `deploy/keycloak/orderhub-realm.json`
- Compose: `deploy/docker-compose*.yml`

---

## Tarefas

- [ ] **0. Linha de base** _(Requisitos: 5, 7)_
  - `git grep -il orderhub | Group-Object { Split-Path $_ }` e `dotnet test OrderHub.slnx` (anotar a contagem de aprovados em *Registro*). Gerar e salvar fora do repositório um token de `alice` para o experimento (vida temporária de 1 h no realm antigo, sem commitar essa mudança).
  - *Checagem:* *Caminhos reais* sem `...` e contagem de testes anotada.
  - Commit: não necessário.

- [ ] **1. Mover pastas e arquivos** _(Requisitos: 1)_
  - `git mv` de cada pasta/arquivo `OrderHub.*` para `AgroLens.*` (src, tests, `.slnx`), do realm para `agrolens-realm.json` e do dashboard para `agrolens-foundation.json`.
  - *Checagem:* `git ls-files | Select-String 'OrderHub\.' ` vazio fora de `.kiro/specs/0[12]*`.
  - Commit: `refactor(infra)!: renomeia projetos e pastas para AgroLens`

- [ ] **2. Namespaces e referências C#** _(Requisitos: 1, 6)_
  - Substituir `OrderHub.` por `AgroLens.` em `*.cs`, `*.csproj`, `*.slnx`, `Directory.Build.props`, Dockerfiles; `AddOrderHubJwtAuth` → `AddAgroLensJwtAuth`; `ENTRYPOINT` dos Dockerfiles.
  - *Checagem:* `dotnet build AgroLens.slnx -c Release` sem warnings.
  - Commit: `refactor(infra)!: renomeia namespaces para AgroLens`

- [ ] **3. Identidade no Keycloak** _(Requisitos: 2, 3)_
  - No realm: `realm`, clients, audience mappers e redirect URIs; `Auth:ValidIssuer`/`Auth:Audience` em appsettings e compose; `TestTokenGenerator` e testes que citam issuer/audience; `app.js` (realm e `client_id`).
  - *Checagem:* `Select-String deploy/keycloak/agrolens-realm.json -Pattern '"realm": "agrolens"'` retorna resultado.
  - Commit: `refactor(auth)!: renomeia realm, clients e audience para agrolens`

- [ ] **4. Compose, bancos e observabilidade** _(Requisitos: 1, 4)_
  - `name: agrolens`, `container_name: agrolens-*`, banco `agrolens_catalog`, usuário padrão `agrolens`, `service.name`, dashboard, `prometheus.yml` se citar nomes, `docs/variaveis-de-ambiente.md`, `deploy/COMANDOS.md`.
  - *Checagem:* `docker compose -f deploy/docker-compose.yml -f deploy/docker-compose.services.yml config -q` passa.
  - Commit: `refactor(infra)!: renomeia projeto compose e containers para agrolens`

- [ ] **5. CI e Postman** _(Requisitos: 1)_
  - `SOLUTION: AgroLens.slnx` e caminhos de teste no `ci.yml`; collections, environment e globals do Postman (`docs/testing/postman/` e `postman/`).
  - *Checagem:* `Select-String .github/workflows/ci.yml -Pattern 'AgroLens.slnx'` retorna resultado.
  - Commit: `ci(infra): aponta pipeline para AgroLens.slnx`

- [ ] **6. Steering e docs vivas** _(Requisitos: 7)_
  - `product.md` (só o nome; o conteúdo muda na spec 04), `structure.md`, `tech.md`, `keycloak-auth.md`, `messaging-rabbitmq.md` (`agrolens.events`), `docker.md`, `git-workflow.md`, `distributed-patterns.md`; README com nota "anteriormente OrderHub"; `docs/glossario.md`.
  - *Checagem:* a consulta `git grep` do critério de aceite retorna só o README.
  - Commit: `docs(docs): atualiza steering e docs para o nome AgroLens`

- [ ] **7. Subir e validar** _(Requisitos: 2, 4, 5)_
  - `docker compose down -v` **somente no ambiente local, após confirmar com o usuário**; depois `up --build -d`. Login de `alice` e `bob` em `/app`; `/me` 200; `iss`/`aud` novos no payload.
  - *Critério:* todos os containers `healthy`; status acima.
  - Se falhar: `docker compose logs keycloak gateway --tail 40`.

- [ ] **8. Regressão** _(Requisitos: 5)_
  - `dotnet test AgroLens.slnx`.
  - *Checagem:* mesma contagem de aprovados da Tarefa 0.
  - Commit: não necessário se nada mudou; senão `test(auth): ajusta testes ao realm agrolens`.

- [ ] **9. Experimento e relatório** _(Requisitos: 3)_
  - Chamar `/me` e `/catalog/v1/products` com o token antigo e com um novo; extrair o motivo do `401` dos logs. Relatório em `docs/experimentos/03-rename-agrolens.md` via `docs/templates/experiment-report.md`.
  - *Checagem:* `Test-Path docs/experimentos/03-rename-agrolens.md`.
  - Commit: `docs(auth): registra experimento de troca de emissor`

- [ ] **10. Fechamento**
  - Resumo de até 6 linhas.
  - Commit final, se restar algo: `chore(infra): conclui renomeação para AgroLens`

---

## Registro de execução

| Data/hora | Tarefa | Situação | Observação |
|---|---|---|---|
| | | | |
