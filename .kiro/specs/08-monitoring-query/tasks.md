# Tarefas 08: Consulta integrada por período

**Objetivo:** serviço Monitoring com `GET /v1/timeline` (composição paralela de Climate e Images, associação temporal e degradação parcial) e tela de consulta e envio em `/app`.

**Ambiente:** Windows + PowerShell, .NET 10, Docker Compose. Usar `curl.exe`. Código, comentários e logs em inglês.

---

## Protocolo de execução (ler antes de começar)

1. **Retomada:** leia **apenas este arquivo**. Vá à primeira tarefa `[ ]`. Rode a *Checagem*: se já feita, marque `[x]` e siga.
2. **Uma tarefa por vez.** Ao concluir, marque `[x]` e faça o commit indicado.
3. **Economia de créditos:** sem docs extras, sem testes além dos listados, sem refatoração, sem pacotes extras, sem bibliotecas JS ou CDN. Cada arquivo escrito uma vez, completo.
4. **Falhas:** no máximo **2 tentativas** por tarefa; persistindo, registre o erro, marque `[!]` e **pare**.
5. **Interrupção:** ao retomar, comece pela *Checagem* da primeira pendente. Não refaça `[x]`.
6. **Resposta final:** no máximo 6 linhas.

Legenda: `[ ]` pendente · `[x]` concluída · `[!]` bloqueada

---

## Caminhos reais (preencher na Tarefa 0)

- Projetos Climate (modelo sem banco): `src/Climate/AgroLens.Climate.{Api,Application,Domain,Infrastructure}`
- Gateway `wwwroot/app`: `src/Gateway/AgroLens.Gateway/wwwroot/app`
- Compose: `deploy/docker-compose.yml`

---

## Tarefas

- [x] **0. Mapear caminhos reais**
  - *Checagem:* seção sem `...`.
  - Commit: não necessário.

- [x] **1. Esqueleto Monitoring** _(Requisitos: 1)_
  - `AgroLens.Monitoring.{Domain,Application,Infrastructure,Api}` no padrão do Climate; Dockerfile; solution.
  - *Checagem:* `Get-ChildItem -Recurse -Filter AgroLens.Monitoring.*.csproj` retorna 4 projetos.
  - Commit: `feat(monitoring): cria esqueleto do servico monitoring`

- [x] **2. Domínio: `TemporalMatcher` e testes** _(Requisitos: 2)_
  - `Timeline`, `TimelineImage`, `TemperaturePoint`, `TemporalMatcher` com tolerância; testes unitários dos casos do design.
  - *Checagem:* `dotnet test` do `AgroLens.Monitoring.Domain.UnitTests` passa.
  - Commit: `feat(monitoring): adiciona associacao temporal entre fotos e medicoes`

- [x] **3. Caso de uso e portas** _(Requisitos: 1, 3, 4, 5)_
  - `GetTimelineQuery`/handler; portas `IClimateClient`, `IImagesClient` retornando `Result`; chave `ParallelFetch`; validador do intervalo.
  - *Checagem:* `Select-String src/Monitoring/**/GetTimelineHandler.cs -Pattern 'WhenAll'` retorna resultado.
  - Commit: `feat(monitoring): adiciona consulta integrada por periodo`

- [x] **4. Clientes HTTP com propagação do token** _(Requisitos: 1, 3)_
  - Clientes tipados, `DelegatingHandler` que repassa `Authorization`, `X-Correlation-Id`; `AddStandardResilienceHandler` (timeout 4 s); paginação de imagens até `MaxImages`.
  - *Checagem:* `Select-String src/Monitoring/**/*.cs -Pattern 'AddStandardResilienceHandler'` retorna resultado.
  - Commit: `feat(monitoring): adiciona clientes de climate e images com resiliencia`

- [x] **5. Endpoint, compose e Gateway** _(Requisitos: 1, 3)_
  - `GET /v1/timeline` com `MonitoringRead`; `Result` → 200/400/503; serviço `monitoring` (5003:8080); rota `/monitoring/{**rest}`; job Prometheus.
  - *Checagem:* `Select-String src/Gateway/**/appsettings.json -Pattern '/monitoring'` retorna resultado.
  - Commit: `feat(gateway): roteia /monitoring para o servico monitoring`

- [x] **6. Tela de consulta em `/app`** _(Requisitos: 6, 8)_
  - Formulário de período (fuso `America/Sao_Paulo`), tabela + gráfico SVG, cartões de fotos (blob com token, caixas em `<canvas>`/SVG sobre a imagem, OCR, estado), atualização a cada 5 s com pendentes.
  - *Checagem:* `Select-String src/Gateway/**/wwwroot/app/app.js -Pattern 'monitoring/v1/timeline'` retorna resultado.
  - Commit: `feat(gateway): adiciona tela de consulta integrada ao cliente web`

- [x] **7. Formulário de envio em `/app`** _(Requisitos: 7)_
  - Visível só com role `uploader` no token; `FormData` com `file` e `capturedAt` (preenchido com o `lastModified` do arquivo, editável); mostra o status da resposta.
  - *Checagem:* `Select-String src/Gateway/**/wwwroot/app/app.js -Pattern 'FormData'` retorna resultado.
  - Commit: `feat(gateway): adiciona envio de fotos ao cliente web`

- [x] **8. Subir e validar ponta a ponta** _(Requisitos: 1–8)_
  - Roteiro dos critérios de aceite no navegador e com `curl.exe`; parar Climate → degradado; parar os dois → 503.
  - Se falhar: `docker compose logs monitoring climate images --tail 40`.

- [x] **9. Integração e arquitetura** _(Requisitos: 1, 3)_
  - `WebApplicationFactory` com fontes simuladas (ok/falha nas 4 combinações, 403 propagado); NetArchTest; matriz de autorização.
  - *Checagem:* `dotnet test AgroLens.slnx` passa.
  - Commit: `test(monitoring): adiciona testes de falha parcial e arquitetura`

- [x] **10. ADR 0012** _(Requisitos: 1, 3)_
  - `docs/adr/0012-consulta-por-composicao.md`.
  - *Checagem:* `Test-Path docs/adr/0012-consulta-por-composicao.md`.
  - Commit: `docs(adr): registra consulta integrada por composicao`

- [x] **11. Experimento e relatório** _(Requisitos: 1, 3)_
  - k6 sequencial × paralelo; Climate parado por 30 s. Relatório `docs/experimentos/08-monitoring-query.md` com prints da tela.
  - *Checagem:* `Test-Path docs/experimentos/08-monitoring-query.md`.
  - Commit: `docs(monitoring): registra experimento de composicao e falha parcial`

- [x] **12. Fechamento**
  - Resumo de até 6 linhas; marcar no `docs/roadmap.md` os critérios de aceite da especificação cobertos.
  - Commit final, se restar algo: `chore(monitoring): conclui consulta integrada da fase 08`

---

## Registro de execução

| Data/hora | Tarefa | Situação | Observação |
|---|---|---|---|
| 2026-12-03 | 12 | concluída | `docs/roadmap.md` seção 7: três critérios da fase 08 marcados como cobertos, com nota das pendências (prints, p95 inconclusivo, ambiente do professor na 09). Critérios de aceite do `requirements.md` não marcados, seguindo a convenção das specs 06/07. Tarefa 8 sem linha própria neste registro. Sem superfície HTTP: nenhuma collection Postman a criar. |
| 2026-11 | 9 | concluída | `AgroLens.Monitoring.Api.IntegrationTests` 9/9 e `AgroLens.Monitoring.Architecture.Tests` 8/8 executados por projeto. `dotnet test AgroLens.slnx` passa, mas `dotnet sln list` mostra só 5 projetos: os `<Folder>` aninhados do `.slnx` são ignorados pelo SDK (defeito anterior, não corrigido aqui). Sem rota HTTP nova: nenhuma collection Postman a criar. |
| 2026-12-03 | 11 | concluída (prints pendentes) | Rodada 2 em ordem inversa (`fault` → `parallel` → `sequential`), com `docker stats` e RAM do host antes de cada uma; script ganhou `try/finally` no `unpause` e `stats-before/after.txt`. Falha parcial: 2 971 req, 0 `503`/`5xx`, 100 % `200` durante a queda (669 degradadas com 20 imagens) → confirmada. Paralelo × sequencial: p95 395 × 385 ms (rodada 1: 958 × 502 ms, host degradado) → inconclusiva, ganho teórico (Images ≤ ~40 ms) menor que a variação entre rodadas. Climate retomado (`paused=false`). Prints `docs/experimentos/img/08-*.png` com o usuário. Sem rota HTTP nova: nenhuma collection Postman a criar. |
| 2026-12-03 | 10 | concluída | `docs/adr/0012-consulta-por-composicao.md` criado no formato dos ADRs 0010/0011; `docs/adr/` não tem índice. Sem superfície HTTP: nenhuma collection Postman a criar. |
| 2026-12-03 | 11 | concluída com pendência | `tests/load/monitoring-timeline.js` e `run-monitoring-experiment.ps1`; compose ganhou `MONITORING_PARALLEL_FETCH`. Medido (1 execução): p95 sequencial 502 ms × paralelo 958 ms, 0 % de falhas; critério não atendido, ver análise. Falha do Climate sob carga **pendente**: Docker Desktop parou (`unable to start`) antes da execução. Prints pendentes (`docs/experimentos/img/08-*.png`). Sem rota HTTP nova: nenhuma collection Postman a criar. |