# Design: Leitura de temperaturas no InfluxDB

## Visão geral
O Climate é um *adapter* entre o domínio (série de `TemperatureReading`) e o InfluxDB. A Application define a porta `ITemperatureReader`; a Infrastructure a implementa com um `HttpClient` tipado chamando a API HTTP do InfluxDB, com o *standard resilience handler* da stack.

## Decisões (com links para ADRs)
- **ADR 0010 — InfluxDB via API HTTP com `HttpClient` tipado:** sem o SDK oficial. Motivos: reaproveita `Microsoft.Extensions.Http.Resilience` (o SDK usa seu próprio cliente HTTP), a consulta é uma só e o formato de resposta (CSV anotado) é simples. Adapter por versão:
  - `ApiVersion = 2` (padrão): `POST /api/v2/query?org=...` com Flux, `Accept: application/csv`.
  - `ApiVersion = 1`: `GET /query?db=...&q=<InfluxQL>&epoch=ms`.
  - `ApiVersion = 3`: SQL via `/api/v3/query_sql` (só se o professor confirmar v3).
- **Sem banco próprio:** o Climate não tem estado; escalar é trivial (fase 11).
- **InfluxDB local só em dev:** `influxdb:2.7` no profile `dev`, inicializado por `DOCKER_INFLUXDB_INIT_*` e por um script que carrega `deploy/influxdb/sample/*.lp` (*line protocol*). Se a amostra do professor chegar em outro formato, um script converte para `.lp`. Até lá, `deploy/influxdb/generate-sample.ps1` gera 7 dias, uma medição a cada 10 min.
- **Readiness degradado:** o InfluxDB é externo e fora do nosso controle. Derrubar o readiness do Climate esconderia o motivo do cliente; ele recebe `503` com título claro.

## Arquitetura lógica e física
```mermaid
flowchart LR
    G[Gateway] -->|/climate/*| C[Climate API]
    C -->|HttpClient + resiliência<br/>token somente leitura| X[(InfluxDB do professor)]
    C -. profile dev .-> L[(influxdb local + amostra)]
```
Porta de dev: `5002:8080`. Rede `internal`; em produção precisa de saída para o host do professor.

## Contratos
### API HTTP/gRPC
`GET /v1/temperatures?from=2026-11-10T14:00:00-03:00&to=2026-11-10T15:00:00-03:00` → `200`
```json
{ "from": "2026-11-10T17:00:00Z", "to": "2026-11-10T18:00:00Z", "unit": "celsius",
  "readings": [ { "timestamp": "2026-11-10T17:10:00Z", "value": 27.4, "sensor": "greenhouse-1" } ] }
```
Policy `ClimateRead`. Erros: `400` (intervalo), `503` (fonte indisponível).
### Eventos publicados / consumidos
Nenhum.

## Modelo de dados
Domínio: `TemperatureReading` (record: `Timestamp` UTC, `Value` decimal, `Sensor` string?) e `TimeRange` (value object: `Create(from, to, maxDays)` → `Result`). Configuração:
```json
"Influx": { "Url": "http://influxdb:8086", "ApiVersion": 2, "Org": "agrolens-dev",
  "Bucket": "temperatures", "Measurement": "temperature", "Field": "value",
  "SensorTag": "sensor", "TimeoutSeconds": 5 }
```
Os valores reais vêm do professor e vão para variáveis de ambiente no deploy.

## Fluxos e tratamento de falhas
- Consulta Flux montada com `from`/`to` formatados pelo servidor (`RFC3339`) e nomes de bucket/measurement/field vindos só da configuração, validados contra `^[A-Za-z0-9_.-]+$` na inicialização.
- Resiliência: timeout por tentativa 2 s, timeout total 5 s, 2 retries com jitter apenas para `5xx`/timeout, circuit breaker (50% de falha em 30 s, mínimo 10 chamadas, aberto por 15 s).
- `BrokenCircuitException`/`TimeoutRejectedException` traduzidas para `Result` de erro `Climate.SourceUnavailable` no adapter → `503` no endpoint.
- Timestamps: o adapter converte para UTC; fuso da fonte vem de `Influx:SourceTimeZone` se o professor confirmar que não é UTC.

## Segurança (escopos e policies)
`ClimateRead`. Token do InfluxDB em `Influx__Token` (nunca em log; `HttpClient` com `Authorization: Token ...` adicionado por `DelegatingHandler`). Token do professor deve ter apenas permissão de leitura no bucket.

## Observabilidade (métricas, logs, traces)
`climate_influx_query_duration` (histograma), `climate_influx_errors_total{kind}`, estado do circuito; spans HTTP de saída via OpenTelemetry. Log da consulta sem o token.

## Testes (unitário, integração, arquitetura, carga, caos)
- Unitários: `TimeRange` (limites), parser de CSV anotado (linhas de anotação, vazias, múltiplas tabelas).
- Integração: Testcontainers `influxdb:2.7`, escreve dados de teste no container efêmero e lê pelo adapter.
- Arquitetura: NetArchTest no padrão dos outros serviços.
- Carga/caos: o experimento (k6 + `docker pause`).

## Riscos e alternativas descartadas
- **Versão desconhecida do InfluxDB:** mitigado pelo adapter por versão; confirmar com o professor antes da 09.
- **InfluxDB inacessível da VPS (porta 8086 fechada):** confirmar a rota; se só houver acesso local, o Climate precisa rodar na mesma rede do InfluxDB.
- **SDK `InfluxDB.Client`:** descartado (ver ADR 0010).
- **Grafana lendo o InfluxDB direto:** fica opcional; não substitui a API porque a especificação exige o cruzamento com as fotos no backend.
