# ADR 0010: Leitura do InfluxDB via API HTTP com resiliência

- **Status:** Aceito
- **Data:** 2026-11-29

## Contexto
O `Climate` lê temperaturas de um InfluxDB que pertence ao professor e é somente leitura para o projeto (regra do produto). O serviço precisa consultar por intervalo, continuar respondendo de forma previsível quando a fonte estiver lenta ou indisponível e não depender de detalhes de armazenamento da fonte. A versão e o esquema reais ainda não foram informados; o desenvolvimento usa o InfluxDB 2.7 local com amostra sintética.

**Conceito da disciplina exercitado:** integração com sistema externo, tolerância a falhas e transparência de acesso (o `Climate` esconde a fonte atrás de `ITemperatureReader`).

## Decisão
Acessar o InfluxDB pela API HTTP (`POST /api/v2/query`, Flux, resposta em CSV anotado) usando `HttpClient`, sem SDK dedicado, atrás da porta `ITemperatureReader` (Application) com o adapter `InfluxV2TemperatureReader` (Infrastructure).

- Configuração em `Influx:*` (URL, organização, bucket, measurement, field, tag do sensor, timeout), validada na inicialização com `ValidateOnStart`. O token vem de `Influx__Token` (variável de ambiente ou User Secrets) e é anexado por `InfluxTokenHandler`, nunca registrado em log.
- A consulta Flux é montada no servidor: `from`/`to` em RFC 3339 UTC e nomes de bucket, measurement e field apenas da configuração, validados contra `^[A-Za-z0-9_.-]+$`. Entrada do cliente nunca entra no texto Flux.
- Resiliência com `AddStandardResilienceHandler`: timeout por tentativa de 2 s, timeout total de 5 s, 2 retries com jitter apenas para `5xx` e timeout, e circuit breaker (50% de falha em 30 s, mínimo de 10 chamadas, aberto por 15 s).
- Falhas da fonte viram `Result` de erro `Climate.SourceUnavailable` e o endpoint responde `503`. O health check usa `/health` do InfluxDB e reporta `Degraded`, sem derrubar o `/health/ready` do serviço.

## Alternativas consideradas
- **SDK `InfluxDB.Client`:** rejeitada. Acrescenta dependência, e o controle fino de timeout, retry e circuit breaker já existe em `Microsoft.Extensions.Http.Resilience`.
- **Conexão direta ao armazenamento ou outro serviço lendo o banco:** rejeitada. Viola a regra de que nenhum serviço lê o banco de outro e a de acesso somente leitura.
- **InfluxQL em vez de Flux:** adiada. Funciona na 1.x e na 2.x com compatibilidade, mas a fonte é tratada como 2.x. Se o professor usar 1.x, troca-se o adapter sem mudar a Application.
- **Cache de leituras no Climate:** fora desta fase; entra se o experimento mostrar necessidade.

## Consequências
### Positivas
- Dependência mínima e comportamento de falha explícito e testável.
- Troca de versão ou de fonte afeta apenas o adapter.
- Fonte indisponível devolve `503` em cerca de 5 s, sem travar a API.

### Negativas
- O parser do CSV anotado é código próprio e acompanha o formato da fonte.
- Se o esquema real (measurement, field, tags, fuso) diferir da amostra, será preciso ajustar a configuração e possivelmente o parser.
- Sem cache, cada consulta vai à fonte, e retries aumentam a carga sobre um InfluxDB já degradado.

## Evidência
- Testes unitários do `InfluxCsvParser` e de `TimeRange`.
- Testes de integração com Testcontainers InfluxDB 2.7 (`ClimateApiFactory`): matriz de autorização 401/200/403, `400` para intervalo inválido e health check.
- Validação manual da tarefa 8: `docker pause` no InfluxDB resulta em `503` em cerca de 5 s e em `200` após `unpause`.
- Experimento com e sem resiliência: `docs/experimentos/06-climate-influxdb.md` (tarefa 11).

## Referências
- Spec: `.kiro/specs/06-climate-influxdb/` (requisitos 3 e 4 e design).
- ADR 0008: pivô para monitoramento agrícola.
