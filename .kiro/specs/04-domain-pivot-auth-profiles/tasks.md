# Tarefas 04: Pivô de domínio e perfis de acesso

**Objetivo:** remover o domínio de e-commerce, transformar o Catalog no esqueleto do Images e trocar roles, scopes e policies para `viewer`/`uploader`, mantendo o OAuth atual.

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

- Projetos Catalog: `src/Catalog/AgroLens.Catalog.{Domain,Application,Infrastructure,Api}/AgroLens.Catalog.*.csproj`
- Testes Catalog: `tests/catalog/AgroLens.Catalog.Api.IntegrationTests`, `tests/catalog/AgroLens.Catalog.Domain.UnitTests`, `tests/AgroLens.Catalog.Architecture.Tests`
- Realm: `deploy/keycloak/agrolens-realm.json`
- Gateway (appsettings, `wwwroot/app`): `src/Gateway/AgroLens.Gateway/appsettings.json`, `src/Gateway/AgroLens.Gateway/appsettings.Development.json`, `src/Gateway/AgroLens.Gateway/wwwroot/app/app.js`

---

## Tarefas

- [x] **0. Mapear caminhos reais** _(Requisitos: 9)_
  - `Get-ChildItem -Recurse -Filter *.csproj | Select -ExpandProperty FullName`; preencher *Caminhos reais*.
  - *Checagem:* seção sem `...`.
  - Commit: não necessário.

- [x] **1. Realm: roles, scopes e usuários** _(Requisitos: 1, 2, 4)_
  - Conforme a tabela "Realm" do design. Remover `customer`, `catalog.*`, `inventory.*`.
  - *Checagem:* `Select-String deploy/keycloak/agrolens-realm.json -Pattern 'images.write','"registrationAllowed": false'` retorna 2 resultados.
  - Commit: `feat(auth)!: troca papéis e escopos para viewer e uploader`

- [x] **2. Policies no BuildingBlocks.Auth** _(Requisitos: 3)_
  - Substituir as constantes e o registro de policies (`ImagesRead`, `ImagesWrite`, `ClimateRead`, `MonitoringRead`, `AdminOnly`).
  - *Checagem:* `Select-String src/building-blocks/AgroLens.BuildingBlocks.Auth/*.cs -Pattern 'ImagesWrite'` retorna resultado.
  - Commit: `feat(auth)!: adiciona policies de imagens, clima e monitoramento`

- [x] **3. Mover Catalog para Images** _(Requisitos: 9)_
  - `git mv` de `src/Catalog` → `src/Images` e `tests/catalog` → `tests/images`, projetos `AgroLens.Catalog.*` → `AgroLens.Images.*`, namespaces, `CatalogDbContext` → `ImagesDbContext`, Dockerfile, `.slnx`, CI.
  - *Checagem:* `Get-ChildItem -Recurse -Filter AgroLens.Images.*.csproj` retorna 4 projetos de `src`.
  - Commit: `refactor(images): move esqueleto do catalog para o servico images`

- [x] **4. Remover domínio de e-commerce** _(Requisitos: 8)_
  - Apagar `Product`, `Money`, commands/queries/handlers/validators/DTOs de produto, `ProductEndpoints`, `IProductRepository`, `ProductRepository`, configuração EF, migration `Initial` e snapshot, testes de produto. Manter `Result`, `Error`, abstrações de handler, decorators, `PaginatedResponse`, `ICurrentUser`.
  - *Checagem:* `git grep -n "Product\|Money" -- src tests` vazio e `dotnet build AgroLens.slnx -c Release` sem warnings.
  - Commit: `refactor(images)!: remove dominio de produtos do e-commerce`

- [x] **5. Endpoint `GET /v1/images` mínimo** _(Requisitos: 5, 9)_
  - `ListImagesQuery`/handler retornando página vazia via porta `IImageReader` (implementação temporária sem tabela, removida na 05); endpoint com `ImagesRead`.
  - *Checagem:* `Select-String src/Images/**/*.cs -Pattern 'Policies.ImagesRead'` retorna resultado.
  - Commit: `feat(images): expoe listagem de imagens protegida por ImagesRead`

- [x] **6. Compose e Gateway** _(Requisitos: 6, 9)_
  - `catalog` → `images`, `postgres-catalog` → `postgres-images` (banco `agrolens_images`, volume `postgres-images-data`), `ConnectionStrings__Images`; rota `/images/{**rest}` no YARP; job do Prometheus; botão "Listar imagens" em `app.js`.
  - *Checagem:* `docker compose -f deploy/docker-compose.yml -f deploy/docker-compose.services.yml config --services` lista `images` e `postgres-images`.
  - Commit: `feat(gateway): roteia /images para o servico images`

- [x] **7. Subir e validar** _(Requisitos: 5, 6, 7)_
  - `up --build -d` (recriar volumes de dev após confirmar com o usuário). `alice` → `GET /images/v1/images` 200; `bob` → 403; sem token → 401 no 5000 e no 5001; `/me` mostra `viewer`/`uploader`.
  - Se falhar: `docker compose logs images gateway --tail 40`.

- [!] **8. Testes: arquitetura e matriz** _(Requisitos: 3, 5, 6, 9)_
  - Atualizar NetArchTest para `AgroLens.Images.*`; matriz anônimo/`alice`/`bob`/`agrolens-cli` × `/me` e `/v1/images`; manter health, CorrelationId, métricas e cadeia de decorators.
  - *Checagem:* `dotnet test AgroLens.slnx` passa.
  - Commit: `test(images): atualiza arquitetura e matriz de autorizacao`

- [x] **9. Steering e docs do domínio** _(Requisitos: 8)_
  - Reescrever `product.md` (serviços Images, Climate, Vision, Monitoring, Alerts; fluxo upload → análise → consulta; glossário `Image`, `Detection`, `OcrResult`, `TemperatureReading`, `Timeline`), `learning-objectives.md`, `structure.md` (pastas novas, `Worker` no Vision), `git-commits.md` (escopos `images`, `climate`, `vision`, `monitoring`, `alerts`, `gateway`, `contracts`, `infra`, `auth`, `docs`, `labs`), exemplos de scopes em `keycloak-auth.md`; `docs/ideia-do-projeto.md` e `docs/mapa-disciplina.md` com o domínio novo; banner "Cancelada pelo pivô (ADR 0008)" no topo dos três arquivos de `02c-inventory-base`.
  - *Checagem:* `Select-String .kiro/steering/product.md -Pattern 'Vision'` retorna resultado.
  - Commit: `docs(docs): descreve dominio de monitoramento agricola no steering`

- [x] **10. ADR 0008** _(Requisitos: 8)_
  - `docs/adr/0008-pivo-monitoramento-agricola.md`: contexto, decisão, reaproveitamento, conceitos de SD que saem e que entram, consequências.
  - *Checagem:* `Test-Path docs/adr/0008-pivo-monitoramento-agricola.md`.
  - Commit: `docs(adr): registra pivo para monitoramento agricola`

- [!] **11. Experimento e relatório** _(Requisitos: 5, 6)_
  - Procedimento da seção *Evidência* do requirements; relatório `docs/experimentos/04-domain-pivot-auth-profiles.md`.
  - *Checagem:* `Test-Path docs/experimentos/04-domain-pivot-auth-profiles.md`.
  - Commit: `docs(auth): registra experimento de autorizacao por perfil`

- [~] **12. Fechamento**
  - Resumo de até 6 linhas.
  - Commit final, se restar algo: `chore(images): conclui pivo de dominio da fase 04`

---

## Registro de execução

| Data/hora | Tarefa | Situação | Observação |
|---|---|---|---|
| | 8 | Bloqueada | Código escrito. Na 1ª execução, Auth passou 12/12 e falhou `Classes_Should_Be_In_Correct_Namespaces` (tipos `<>z__ReadOnlySingleElementList` gerados pelo compilador), já corrigida. Depois disso o terminal parou de executar comandos; falta rodar `dotnet test AgroLens.slnx` e commitar. |
