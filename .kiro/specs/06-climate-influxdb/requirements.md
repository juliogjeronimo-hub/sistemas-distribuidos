# Requisitos: Leitura de temperaturas no InfluxDB

> **Pré-requisito:** spec `04-domain-pivot-auth-profiles` (policy `ClimateRead`, scope `climate.read`). Pode ser executada em paralelo com a `05`. A `08` consome este serviço.

## Contexto
RF-07 da especificação: o backend consulta, **somente leitura**, o InfluxDB mantido pelo professor, que recebe uma medição de temperatura a cada ~10 minutos. O grupo não cria sensores nem escreve nesse banco. Faltam dados do professor: versão, URL, organização, bucket, *measurement*, campos, tags, fuso e token. Até lá, o desenvolvimento usa um InfluxDB local carregado com a amostra fornecida (ou com dados sintéticos no mesmo formato).

Novo serviço **Climate** (`AgroLens.Climate.{Domain,Application,Infrastructure,Api}`), sem banco próprio: o InfluxDB externo é a fonte de verdade.

## Conceito de SD exercitado
- **Tópico da disciplina:** integração com sistema externo fora do nosso controle (heterogeneidade, transparência de acesso); tolerância a falhas por timeout, retry e circuit breaker; segurança por menor privilégio (token somente leitura).
- **Premissas do modelo de sistema:** o InfluxDB pode estar lento, fora do ar ou inacessível pela rede (falha por omissão); timestamps em UTC ou em fuso a confirmar.

## Requisitos (EARS)
1. QUANDO um `viewer` chamar `GET /v1/temperatures?from&to` com datas ISO 8601 com offset, O SISTEMA DEVE devolver as medições do intervalo `[from, to)` ordenadas por tempo, com `timestamp` (UTC), `value`, `unit` e `sensor` (tag, se houver).
2. SE `from >= to`, se faltar algum dos dois ou se o intervalo passar de `Climate:MaxRangeDays` (padrão 31), ENTÃO O SISTEMA DEVE responder `400` em `ProblemDetails`.
3. O SISTEMA DEVE ler a conexão (`Influx:Url`, `Influx:Org`, `Influx:Bucket`, `Influx:Measurement`, `Influx:Field`, `Influx:ApiVersion`) de configuração e o token de `Influx__Token` (variável de ambiente/User Secrets), nunca do repositório.
4. O SISTEMA DEVE executar apenas consultas de leitura e montar a consulta com parâmetros validados (sem concatenar texto do usuário).
5. SE o InfluxDB não responder em `Influx:TimeoutSeconds` (padrão 5), ENTÃO O SISTEMA DEVE responder `503` com `ProblemDetails` (`title: "Temperature source unavailable"`).
6. ENQUANTO o circuito estiver aberto, O SISTEMA DEVE responder `503` imediatamente, sem chamar o InfluxDB.
7. O SISTEMA DEVE expor `/health/ready` indicando o InfluxDB como dependência *degradada* (não derruba o readiness, para o Gateway continuar roteando e o cliente receber `503` explicativo).
8. ONDE o profile `dev` estiver ativo, O SISTEMA DEVE subir um InfluxDB local carregado com a amostra de `deploy/influxdb/sample/`.

## Critérios de aceite
- [ ] `alice` → `GET /climate/v1/temperatures?from&to` → 200 com as medições da amostra local; `bob` → 403; anônimo → 401.
- [ ] Intervalo invertido ou de 40 dias → 400.
- [ ] InfluxDB parado → 503 em até `TimeoutSeconds` + margem; após N falhas, 503 imediato (circuito aberto) e recuperação automática.
- [ ] `git grep -i "influx.*token" -- deploy src` não contém valor de token.
- [ ] Testes unitários do parser e da validação; integração com Testcontainers (InfluxDB 2.7) passam.

## Evidência / experimento
- **Hipótese:** sem timeout e circuit breaker, uma queda do InfluxDB externo prende threads e degrada todo o serviço; com eles, a falha fica contida e mensurável.
- **Procedimento:** k6 com 10 VUs em `GET /v1/temperatures` por 2 min; no minuto 1, pausar o container do InfluxDB (`docker pause`) por 30 s. Repetir com o *resilience handler* desligado.
- **Métrica de sucesso:** com resiliência, p95 durante a falha ≤ timeout configurado e respostas 503 imediatas com o circuito aberto; sem resiliência, p95 cresce até o timeout padrão do `HttpClient`.
- **Relatório:** `docs/experimentos/06-climate-influxdb.md`

## Fora de escopo
- Escrever no InfluxDB do professor (proibido); agregações (média por hora) além do retorno bruto.
- Cache Redis (fase 12) e gRPC (fase 14).
- Alertas de temperatura (fase 10).
