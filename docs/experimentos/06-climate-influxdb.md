# Experimento 06: leitura de temperaturas com o InfluxDB indisponível

- **Spec relacionada:** `06-climate-influxdb`
- **Data:** 2026-11-30 (UTC)

## Objetivo
Comparar o comportamento de `GET /v1/temperatures` do Climate quando o InfluxDB fica indisponível por 30 s, com o handler de resiliência ligado (`resilient`) e desligado (`none`).

## Conceito de SD
Tolerância a falhas e integração com sistema externo. A resiliência (timeout por tentativa, retry, circuit breaker) limita o efeito da falha de uma dependência sobre quem consome o serviço.

Evidência produzida: este relatório, com `summary.json` do k6 de cada modo (reproduzível pelo script abaixo).

## Hipótese
- Sem resiliência, as requisições feitas durante a falha ficam penduradas até o InfluxDB voltar.
- Com resiliência, essas requisições falham rápido com `503` (limitadas pelo timeout total de 5 s) e o serviço volta a responder `200` depois que o InfluxDB retorna.

## Ambiente
- Docker Compose local (Windows): `gateway`, `climate`, `influxdb:2.7` (amostra sintética de 7 dias, 10 min), `keycloak`.
- Resiliência do `climate` (`AddStandardResilienceHandler`): timeout total 5 s, timeout por tentativa 2 s, 2 retries com jitter, circuit breaker com `FailureRatio` 0,5, `SamplingDuration` 30 s, `MinimumThroughput` 10 e `BreakDuration` 15 s.
- Modo `none`: `Influx__ResilienceEnabled=false` (variável `INFLUX_RESILIENCE_ENABLED`); o handler não é registrado e o `HttpClient` não tem timeout.
- Carga: k6 (`grafana/k6` em contêiner), 10 VUs, 120 s, `sleep(0.1)` entre requisições, intervalo consultado de 30 dias (resposta com ~1 000 leituras), via Gateway, com token de `alice` (PKCE).
- Falha: `docker pause agrolens-influxdb` aos 60 s e `docker unpause` 30 s depois.

## Procedimento (reprodutível)
Com o ambiente de pé (`deploy/`, profile `dev`), executar em sequência:

```powershell
powershell -ExecutionPolicy Bypass -File tests\load\run-climate-experiment.ps1 -Mode resilient
powershell -ExecutionPolicy Bypass -File tests\load\run-climate-experiment.ps1 -Mode none
```

O script recria o `climate` com o modo escolhido, espera ficar `healthy`, obtém o token, faz uma requisição de aquecimento (exige `200`), inicia o k6 (`tests/load/climate-influx-failure.js`), pausa o InfluxDB após 60 s e o retoma após 30 s. Saídas em `tests/load/results/<modo>/` (`summary.json`, `k6.log`, `warmup.txt`, `pause.txt`, `unpause.txt`, `climate.log`, `done.txt`). Essa pasta não é versionada.

O k6 classifica cada requisição na fase (`before` < 60 s, `during` 60–90 s, `after` ≥ 90 s) pelo instante em que ela **começa**, medido a partir do `setup()`.

## Resultados
Janela real de falha (`pause.txt` e `unpause.txt`):

| Modo | Pause (UTC) | Unpause (UTC) | Duração |
|---|---|---|---|
| `resilient` | 00:11:13,644 | 00:11:44,082 | 30,4 s |
| `none` | 00:14:57,476 | 00:15:27,866 | 30,4 s |

Aquecimento: `200` nos dois modos.

Latência (ms) e status por fase, de `summary.json`:

| Modo | Fase | Mediana | p95 | p99 | Máx. | 200 | 503 | Outros |
|---|---|---|---|---|---|---|---|---|
| `resilient` | before | 216,3 | 571,8 | 1 007,9 | 5 969,2 | 1 652 | 10 | 0 |
| `resilient` | during | 2 681,9 | 5 076,3 | 5 100,8 | 5 120,2 | 0 | 99 | 0 |
| `resilient` | after | 79,3 | 347,7 | 674,4 | 1 023,4 | 497 | 880 | 0 |
| `none` | before | 279,7 | 772,8 | 1 310,2 | 30 723,2 | 1 380 | 0 | 0 |
| `none` | during | 281,0 | 353,1 | 363,8 | 366,5 | 9 | 0 | 0 |
| `none` | after | 199,6 | 392,6 | 663,8 | 1 185,5 | 942 | 0 | 0 |

Totais:

| Modo | Requisições | 200 | 503 | `http_req_failed` |
|---|---|---|---|---|
| `resilient` | 3 138 | 2 149 | 989 | 31,5 % |
| `none` | 2 331 | 2 331 | 0 | 0 % |

Vazão observada no `k6.log` (iterações concluídas acumuladas, uma linha por segundo):

- `none`: de 1 m 00 s a 1 m 29 s o contador fica parado em 1 370; volta a andar em 1 m 30 s.
- `resilient`: parado em 1 652 de 1 m 00 s a 1 m 05 s; depois sobe 10 a cada ~5 s (1 662 em 1 m 06 s, 1 672 em 1 m 11 s, 1 682 em 1 m 16 s, 1 692 em 1 m 21 s). A partir de 1 m 30 s sobe cerca de 40 a 80 por segundo (1 708 em 1 m 29 s, 2 631 em 1 m 43 s) e, de 1 m 44 s em diante, cerca de 25 a 35 por segundo.

## Análise
**Sem resiliência.** Durante a falha nenhuma requisição foi concluída: as 10 requisições em voo (uma por VU) ficaram penduradas e terminaram com `200` logo depois do `unpause`, com duração máxima de 30 723 ms, que é a duração da pausa. Esses 10 pedidos foram contados na fase `before`, porque começaram antes dos 60 s (1 380 `200` em `before` = 1 370 + 10). Os 9 `200` de `during` têm mediana de 281 ms e correspondem a pedidos iniciados nos instantes finais da janela, depois do `unpause` e antes de 90 s do relógio do k6. O cliente HTTP não tem timeout, então a falha do InfluxDB se transforma em espera sem limite para o chamador (aqui limitada só pelo fim da pausa).

**Com resiliência.** Durante a falha, os 10 pedidos em voo e os seguintes falharam com `503` em até ~5,1 s (máximo de `during` 5 120 ms, p99 5 101 ms), em linha com o timeout total de 5 s. Os 99 `503` de `during` mais os 10 de `before` somam 109 respostas lentas (~5 s) e rápidas. A mediana de `during` (2 682 ms) indica mistura de respostas que esperaram o timeout e de respostas rejeitadas de imediato.

**Os 10 `503` em `before`.** A hipótese inicial era desalinhamento entre o relógio do script e o início do k6 (o contêiner leva alguns segundos para subir). Os dados não sustentam isso como causa principal: nos dois modos o contador de iterações para exatamente em 1 m 00 s, ou seja, a pausa ocorreu muito perto dos 60 s do k6. A explicação que bate com os números é a regra de classificação por início da requisição: no instante da pausa há 10 requisições em voo (10 VUs), todas iniciadas antes dos 60 s. No modo `none` essas 10 terminam em `200` após ~30 s (classificadas `before`); no modo `resilient` terminam em `503` após ~5 s. Por isso `before` contém 10 respostas "da falha" nos dois modos. Um desalinhamento de menos de 1 s entre o relógio do script e o do k6 não é descartado, mas não foi medido.

**Custo da recuperação.** Depois do `unpause` (~1 m 30 s no relógio do k6) o modo `resilient` continuou devolvendo `503` por mais ~13 s: 880 dos 1 377 pedidos de `after` (64 %) foram `503` rápidos, e a vazão cai para ~25–35 por segundo (respostas `200` reais) a partir de 1 m 44 s. O padrão é compatível com o circuit breaker aberto, com `BreakDuration` de 15 s, rejeitando sem consultar o InfluxDB. Essa associação é inferência a partir da vazão e das durações (a mediana de `after` é 79 ms, menor que a de `before`, por causa das rejeições imediatas); o `climate.log` guarda só as últimas 60 linhas e não contém evento do breaker.

**Comparação.** A resiliência trocou espera ilimitada (30,7 s sem resposta) por falha explícita e limitada (≤ ~5,1 s), ao custo de uma janela de ~13 s de `503` após a volta do InfluxDB. Em número bruto de requisições, `resilient` concluiu mais (3 138 contra 2 331), mas isso reflete respostas de erro rápidas, não mais trabalho útil: `200` foram 2 149 contra 2 331.

## Conclusão
- A hipótese foi confirmada nesta execução: sem resiliência as requisições ficam penduradas até o InfluxDB voltar; com resiliência falham em ≤ ~5,1 s com `503` e o serviço volta a `200` sem reinício.
- O comportamento do circuit breaker aumenta o tempo até a recuperação plena (~13 s após o `unpause`). O ajuste de `BreakDuration` é um trade-off entre proteger o InfluxDB e voltar rápido; esse ajuste não foi testado.
- Mantém-se a resiliência ligada como padrão (`ResilienceEnabled = true`); o modo `none` existe só para o experimento.

## Limitações
- Uma única execução por modo; sem repetição nem intervalo de confiança.
- Classificação por fase pelo início da requisição: as 10 requisições em voo na pausa aparecem em `before`. A hipótese de desalinhamento de relógio entre o script e o k6 não foi medida, e o estado do circuit breaker não foi observado diretamente (apenas inferido da vazão).
- `climate.log` contém só as últimas 60 linhas, sem eventos de falha ou do breaker.
- O timeout do Gateway não foi investigado; no modo `none` a espera de 30 s terminou porque o InfluxDB voltou.
- Cliente k6, Gateway, Climate e InfluxDB no mesmo host; a latência absoluta não representa um ambiente distribuído real. A amostra de dados é sintética.
