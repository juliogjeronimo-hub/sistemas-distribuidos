# Tarefas 06: Leitura de temperaturas no InfluxDB

**Objetivo:** serviço Climate com `GET /v1/temperatures` sobre o InfluxDB (somente leitura), resiliente a falhas, e InfluxDB local com amostra para desenvolvimento.

**Ambiente:** Windows + PowerShell, .NET 10, Docker Compose. Usar `curl.exe`. Código, comentários e logs em inglês.

---

## Protocolo de execução (ler antes de começar)

1. **Retomada:** leia **apenas este arquivo**. Vá à primeira tarefa `[ ]`. Rode a *Checagem*: se já feita, marque `[x]` e siga.
2. **Uma tarefa por vez.** Ao concluir, marque `[x]` e faça o commit indicado.
3. **Economia de créditos:** sem docs extras, sem testes além dos listados, sem refatoração, sem pacotes extras além de `Testcontainers.InfluxDb`. Cada arquivo escrito uma vez, completo.
4. **Falhas:** no máximo **2 tentativas** por tarefa; persistindo, registre o erro, marque `[!]` e **pare**.
5. **Interrupção:** ao retomar, comece pela *Checagem* da primeira pendente. Não refaça `[x]`.
6. **Resposta final:** no máximo 6 linhas.

Legenda: `[ ]` pendente · `[x]` concluída · `[!]` bloqueada

---

## Caminhos reais (preencher na Tarefa 0)

- Projetos Images (modelo): `src/images/AgroLens.Images.{Domain,Application,Infrastructure,Api}`; testes em `tests/images/AgroLens.Images.{Domain.UnitTests,Api.IntegrationTests}`
- Amostra do professor (se já recebida): não recebida (nenhum arquivo InfluxDB no repositório); usar amostra sintética
- Compose: `deploy/docker-compose.yml` (+ `docker-compose.override.yml`, `docker-compose.services.yml`, `docker-compose.debug.yml`)

Registro da fonte: amostra sintética. Versão InfluxDB 2.7, measurement/field/tags/fuso a definir em `deploy/influxdb/generate-sample.ps1` (tarefa 6), conforme o design.

---

## Tarefas

- [x] **0. Mapear caminhos e dados da fonte**
  - Preencher *Caminhos reais*. Se a amostra do professor existir, anotar versão, measurement, field, tags e fuso em *Registro*; senão, registrar "amostra sintética".
  - *Checagem:* seção sem `...`.
  - Commit: não necessário.

- [x] **1. Esqueleto Climate** _(Requisitos: 1)_
  - `AgroLens.Climate.{Domain,Application,Infrastructure,Api}` no padrão do Images (sem EF), Dockerfile, solution, `AddAgroLensJwtAuth`, health, CorrelationId, OpenTelemetry.
  - *Checagem:* `Get-ChildItem -Recurse -Filter AgroLens.Climate.*.csproj` retorna 4 projetos.
  - Commit: `feat(climate): cria esqueleto do servico climate`

- [x] **2. Domínio e testes** _(Requisitos: 1, 2)_
  - `TemperatureReading`, `TimeRange.Create` com `Result`; testes unitários dos limites.
  - *Checagem:* `dotnet test` do `AgroLens.Climate.Domain.UnitTests` passa.
  - Commit: `feat(climate): adiciona TimeRange e TemperatureReading`

- [x] **3. Caso de uso** _(Requisitos: 1, 2, 5)_
  - Porta `ITemperatureReader`; `GetTemperaturesQuery`/handler; validador; erro `Climate.SourceUnavailable`.
  - *Checagem:* `Select-String src/Climate/**/GetTemperaturesHandler.cs -Pattern 'ITemperatureReader'` retorna resultado.
  - Commit: `feat(climate): adiciona consulta de temperaturas por intervalo`

- [x] **4. Adapter InfluxDB v2 + parser** _(Requisitos: 3, 4, 5, 6)_
  - `InfluxOptions` (validados na inicialização), `InfluxV2TemperatureReader` (Flux, CSV anotado), `InfluxTokenHandler`, `AddStandardResilienceHandler` com os valores do design; testes unitários do parser.
  - *Checagem:* `dotnet test` dos unitários do Climate passa.
  - Commit: `feat(climate): adiciona leitor do InfluxDB com resiliencia`

- [x] **5. Endpoint e health** _(Requisitos: 1, 2, 5, 6, 7)_
  - `GET /v1/temperatures` com `ClimateRead`; `Result` → 200/400/503; health check do InfluxDB (`/ping` ou `/health`) com status `Degraded`.
  - *Checagem:* `Select-String src/Climate/**/*.cs -Pattern 'Policies.ClimateRead'` retorna resultado.
  - Commit: `feat(climate): expoe endpoint de temperaturas`

- [x] **6. InfluxDB local e amostra** _(Requisitos: 8)_
  - Serviço `influxdb` (`influxdb:2.7`, profile `dev`, volume nomeado, rede `data`, porta 8086 só no `debug`); `deploy/influxdb/generate-sample.ps1` (7 dias, 10 min) e script de carga; `.lp` gerado não versionado se for grande.
  - *Checagem:* `docker compose --profile dev ... config --services` lista `influxdb`.
  - Commit: `feat(infra): adiciona influxdb local com amostra de temperaturas`

- [x] **7. Compose e Gateway** _(Requisitos: 3)_
  - Serviço `climate` (5002:8080, `Influx__*` por variável, token por `.env` não versionado); rota `/climate/{**rest}` no YARP; job no Prometheus; `docs/variaveis-de-ambiente.md`.
  - *Checagem:* `Select-String src/Gateway/**/appsettings.json -Pattern '/climate'` retorna resultado.
  - Commit: `feat(gateway): roteia /climate para o servico climate`

- [x] **8. Subir e validar** _(Requisitos: 1, 2, 5, 6)_
  - `alice` → 200 com dados; `bob` → 403; intervalo inválido → 400; `docker pause` no InfluxDB → 503.
  - Se falhar: `docker compose logs climate influxdb --tail 40`.

- [x] **9. Integração e arquitetura** _(Requisitos: 1, 4)_
  - Testcontainers InfluxDB 2.7; NetArchTest; matriz de autorização do endpoint.
  - *Checagem:* `dotnet test AgroLens.slnx` passa.
  - Commit: `test(climate): adiciona integracao com influxdb e arquitetura`

- [x] **10. ADR 0010** _(Requisitos: 3, 4)_
  - `docs/adr/0010-influxdb-via-api-http.md`.
  - *Checagem:* `Test-Path docs/adr/0010-influxdb-via-api-http.md`.
  - Commit: `docs(adr): registra acesso ao influxdb via api http`

- [x] **11. Experimento e relatório** _(Requisitos: 5, 6)_
  - k6 com `docker pause`, com e sem resiliência. Relatório `docs/experimentos/06-climate-influxdb.md`.
  - *Checagem:* `Test-Path docs/experimentos/06-climate-influxdb.md`.
  - Commit: `docs(climate): registra experimento de falha do influxdb`

- [x] **12. Fechamento**
  - Resumo de até 6 linhas.
  - Commit final, se restar algo: `chore(climate): conclui leitura de temperaturas da fase 06`

---

## Registro de execução

| Data/hora | Tarefa | Situação | Observação |
|---|---|---|---|
| - | 0 | Concluída | Caminhos mapeados; fonte: amostra sintética (sem amostra do professor) |
| - | 1 | Concluída | 4 projetos em `src/Climate`, build ok; commit não confirmado (terminal sem saída) |
| - | 2 | Concluída | `TimeRange`, `TemperatureReading`, `Result`/`Error`; 5 testes passam |
| - | 3 | Concluída | `ITemperatureReader`, `GetTemperaturesQuery`/handler, validador, `Error.SourceUnavailable`; build da Application ok |
| - | 4 | Concluída | `InfluxOptions` + validador (`ValidateOnStart`), `InfluxV2TemperatureReader`, `InfluxCsvParser`, `InfluxTokenHandler`, resiliência; 4 testes do parser passam. Sem `Influx__Token` a API não inicia (intencional) |
| - | 6 | Concluída | Serviço `influxdb` (profile `dev`, volume, redes `data`+`internal`, 8086 no `debug`), `generate-sample.ps1` (1009 pontos, `.lp` ignorado no git), `load-sample.sh` via initdb; `config --services` lista `influxdb`. Rodar script com `-ExecutionPolicy Bypass` |
| - | 5 | Concluída | `GET /v1/temperatures` (`Policies.ClimateRead`, 200/400/503), `InfluxHealthCheck` (`/health`, `Degraded`); handler/validator/`ClimateSettings` na DI; build ok, 5+4 testes passam |
| - | 7 | Concluída | Serviço `climate` (5002:8080, `Influx__*`, `INFLUX_TOKEN` via `deploy/.env`, padrão dev `agrolens-dev-token`), rota `/climate/{**rest}` no YARP, job no Prometheus, seção Climate em `docs/variaveis-de-ambiente.md` |
| - | 8 | Concluída | Via Gateway: `alice` 200 (1009 leituras), `bob` 403, sem token 401, `from>to` 400; `docker pause` no InfluxDB → 503 em ~5 s; após `unpause` volta a 200. Corrigido CRLF no `.lp` (`generate-sample.ps1`); após falha do init, recriar com `up -d --force-recreate -V influxdb` (volume anônimo `/etc/influxdb2` guarda config) |
| - | 9 | Concluída | Bloqueio resolvido pelo usuário: testes rodados e commit `4a61fb4` feito. Histórico: testes escritos (`ClimateApiFactory` com Testcontainers InfluxDB 2.7, matriz 401/200/403/403, 400, health; NetArchTest). Corrigido `AgroLens.slnx`: pastas raiz duplicadas (`/src/Climate/`, `/tests/climate/`, `/tests/images/`) faziam `dotnet test AgroLens.slnx` ignorar os testes Domain/Api/Architecture do Climate. Não confirmado: a execução anterior dos testes de integração travou em "Execução de teste para ..."; nesta sessão o terminal parou de executar comandos. Rodar `dotnet test tests/climate/AgroLens.Climate.Api.IntegrationTests` e `dotnet test AgroLens.slnx` |
| - | 10 | Concluída | `docs/adr/0010-influxdb-via-api-http.md` criado (formato do template, conceito e evidência declarados) |
| - | 11 | Bloqueada | Preparado (não commitado): chave `Influx:ResilienceEnabled` (padrão `true`; `false` não registra o resilience handler) em `InfluxOptions` e `ServiceCollectionExtensions`, variável `INFLUX_RESILIENCE_ENABLED` no compose, `tests/load/climate-influx-failure.js` (k6, 10 VUs, 120 s, métricas por fase) e `tests/load/run-climate-experiment.ps1 -Mode resilient|none` (recria `climate`, token de `alice` por PKCE, `docker pause` do InfluxDB de 60 s a 90 s). 1ª execução: aquecimento recebeu 403 (token `client_credentials` sem role `viewer`; corrigido para PKCE com `climate.read`). 2ª execução: o terminal parou de executar comandos (saída vazia, processos em background terminam sem rodar). Nenhum número medido; relatório não escrito. Retomar: `powershell -ExecutionPolicy Bypass -File tests\load\run-climate-experiment.ps1 -Mode resilient`, depois `-Mode none`; resultados em `tests/load/results/<modo>/summary.json` |
| 2026-11-30 | 11 | Concluída | Experimento rodado pelo usuário nos dois modos; relatório `docs/experimentos/06-climate-influxdb.md`. `resilient`: durante a falha 99 × `503` (máx. 5,1 s), 880 × `503` após o `unpause` (circuit breaker, inferido); `none`: requisições penduradas até 30,7 s, nenhum `503`. Os 10 `503` em `before` são as requisições em voo na pausa (fase pelo início da requisição). `tests/load/results/` ignorado no git. Build da Api e unitários do Climate ok |
| 2026-11-30 | 12 | Concluída | Fase 06 fechada: Climate com `GET /v1/temperatures` (200/400/401/403/503), leitor InfluxDB v2 com resiliência desligável, InfluxDB local com amostra, rota no Gateway, testes (unitários, integração, arquitetura), ADR 0010 e experimento 06 |
