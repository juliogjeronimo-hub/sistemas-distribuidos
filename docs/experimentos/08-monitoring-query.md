# Experimento 08: consulta integrada sequencial × paralela e falha parcial do Climate

- **Spec relacionada:** `08-monitoring-query`
- **Data:** 2026-12-03 (UTC)
- **Situação:** parte A (sequencial × paralelo) **medida**, uma execução por modo. Parte B (Climate parado por 30 s) **pendente**: o Docker Desktop parou de responder (`Docker Desktop is unable to start`) antes da execução. A repetição da parte A em ordem inversa também não rodou pelo mesmo motivo.

## Objetivo
Medir o efeito de buscar Climate e Images em paralelo (`Monitoring:ParallelFetch = true`) contra em sequência (`false`) na latência de `GET /v1/timeline`, e verificar que a resposta degradada mantém a consulta útil quando o Climate fica fora por 30 s.

## Conceito de SD
Cliente-servidor em vários níveis e composição de serviços (*API composition*, ADR 0012): o Monitoring é servidor do navegador e cliente de Climate e Images. Tolerância a falhas parciais: uma fonte fora vira `sources.<fonte> = "unavailable"` com `200`, e não um erro da consulta inteira.

Evidência produzida: este relatório, com o `summary.json` do k6 de cada modo (reproduzível pelo script abaixo).

## Hipótese
- Com chamadas paralelas, a latência da consulta fica perto da latência da fonte mais lenta; com chamadas sequenciais, perto da soma das duas. Critério: p95 paralelo < p95 sequencial.
- Com o Climate parado, 100 % das respostas são `200` com `sources.climate = "unavailable"` e imagens presentes, sem nenhum `5xx`.

## Ambiente
- Docker Compose local (Windows, Docker Desktop), profile `dev`: `gateway`, `monitoring`, `climate`, `images`, `vision`, `influxdb:2.7`, `keycloak`, `postgres-images`, `rabbitmq` e os demais serviços de apoio. Todos no mesmo host.
- Limites: `monitoring`, `climate` e `images` com `cpus: 0.5` e `mem_limit: 256m` cada.
- Monitoring: `AddStandardResilienceHandler` por fonte com timeout total de 4 s e timeout por tentativa de 2 s (demais parâmetros no padrão do pacote). `MaxImages` 200, `MatchToleranceMinutes` 10.
- Chave do experimento: `Monitoring:ParallelFetch` vem da variável `MONITORING_PARALLEL_FETCH` do compose (padrão `true`). O valor efetivo no contêiner fica em `parallel-fetch.txt`.
- Dados: janela de 1 dia, `2026-12-02T06:40:00Z` a `2026-12-03T06:40:00Z` (último dia da amostra sintética do InfluxDB, passo de 10 min): **144 medições** e **20 fotos** (11 já existentes e 9 enviadas por `bob` pelo script, com `capturedAt` espalhado no dia), todas em estado final antes da carga.
- Carga: k6 (`grafana/k6` em contêiner), 10 VUs, 120 s, `sleep(0.1)` entre requisições, via Gateway (`/monitoring/v1/timeline`), com token de `alice` (`viewer`, PKCE).

## Procedimento (reprodutível)
Com o ambiente de pé (`deploy/`, profile `dev`), executar **um modo por vez**:

```powershell
powershell -ExecutionPolicy Bypass -File tests\load\run-monitoring-experiment.ps1 -Mode sequential
powershell -ExecutionPolicy Bypass -File tests\load\run-monitoring-experiment.ps1 -Mode parallel
powershell -ExecutionPolicy Bypass -File tests\load\run-monitoring-experiment.ps1 -Mode fault
```

O script (`tests/load/run-monitoring-experiment.ps1`):
1. recria só o `monitoring` com `MONITORING_PARALLEL_FETCH` (`false` em `sequential`, `true` nos outros) e espera `healthy`;
2. calcula a janela a partir do último ponto de `deploy/influxdb/sample/temperatures.lp`;
3. obtém o token de `alice`, conta as fotos da janela e, se faltar, envia o restante com `bob` até 20 (`seed.txt`); espera não haver `Pending`/`Processing`;
4. faz uma consulta de aquecimento (exige `sources.climate = ok` e `sources.images = ok`);
5. roda o k6 (`tests/load/monitoring-timeline.js`); no modo `fault`, executa `docker pause agrolens-climate` aos 60 s e `docker unpause` 30 s depois.

Saídas em `tests/load/results/monitoring/<modo>/` (`summary.json`, `k6.log`, `window.txt`, `images.txt`, `seed.txt`, `warmup.txt`, `parallel-fetch.txt`, `monitoring.log`, `done.txt` e, no modo `fault`, `pause.txt`/`unpause.txt`). A pasta não é versionada.

O k6 classifica cada requisição na fase (`before` < 60 s, `during` 60–90 s, `after` ≥ 90 s) pelo instante em que ela começa; fora do modo `fault`, tudo cai em `before`. Cada resposta é contada como `ok`, `degraded_climate`, `degraded_images`, `503`, `5xx_other` ou `other`.

## Resultados

### A. Sequencial × paralelo (medido)
Aquecimento: `climate=ok images=ok`, 144 medições e 20 imagens nos dois modos. Todas as respostas da carga vieram com 144 medições e 20 imagens (`temperatures_returned` e `images_returned` constantes).

Latência de `http_req_duration` (ms), de `summary.json`:

| Modo | Requisições | Vazão (req/s) | Mín. | Mediana | p95 | p99 | Máx. |
|---|---|---|---|---|---|---|---|
| `sequential` | 3 633 | 30,2 | 20,5 | 190,8 | 502,4 | 798,5 | 1 733,4 |
| `parallel` | 2 177 | 18,1 | 32,7 | 369,9 | 958,3 | 1 390,8 | 3 862,3 |

Status: 100 % `200` com `sources` `ok`/`ok` nos dois modos (`result_before_ok` = total de requisições; `http_req_failed` = 0 %). Nenhum `503`, `5xx` ou resposta degradada.

Tempo das chamadas às fontes nas últimas 60 linhas de `monitoring.log` (amostra pequena, logs do `HttpClient`/Polly):

| Modo | Climate | Images |
|---|---|---|
| `sequential` | 70–146 ms | 5–10 ms |
| `parallel` | 176–749 ms | ~32 ms |

### B. Climate parado por 30 s (pendente)
Não executado. As três execuções disparadas depois da parte A (`parallel` e `sequential` da repetição e `fault`) falharam no primeiro comando Docker com `request returned 500 Internal Server Error for API route ... dockerDesktopLinuxEngine/_ping` e `Docker Desktop is unable to start`. Nenhuma chegou a pausar o Climate. Para completar, reiniciar o Docker Desktop, subir o compose e rodar `-Mode fault`; preencher a tabela:

| Fase | Mediana | p95 | p99 | Máx. | `ok` | `degraded_climate` | `503` | `5xx_other` |
|---|---|---|---|---|---|---|---|---|
| before | pendente | pendente | pendente | pendente | pendente | pendente | pendente | pendente |
| during | pendente | pendente | pendente | pendente | pendente | pendente | pendente | pendente |
| after | pendente | pendente | pendente | pendente | pendente | pendente | pendente | pendente |

A validação manual da tarefa 8 já registrou o comportamento funcional (Climate parado → `200` com `sources.climate = "unavailable"`; Climate e Images parados → `503`); falta a medição sob carga.

### Prints da tela (pendentes)
A captura precisa ser feita manualmente no navegador (`http://localhost:5000/app/`) e salva nos caminhos abaixo:

- Consulta de `alice` com tabela, gráfico SVG e cartões de fotos: ![consulta](img/08-consulta-alice.png)
- Cartão de foto com caixas de detecção e texto OCR: ![cartão](img/08-cartao-deteccoes.png)
- Formulário de envio visível para `bob`: ![envio](img/08-envio-bob.png)
- Foto `Pending` mudando para `Completed` sem recarregar: ![pendente](img/08-pending-completed.png)
- Consulta com o Climate parado (`sources.climate = "unavailable"`): ![degradado](img/08-climate-unavailable.png)

## Análise
**A hipótese não se confirmou nesta execução.** O p95 paralelo (958 ms) ficou maior que o sequencial (502 ms), e a vazão caiu de 30,2 para 18,1 req/s.

**Ganho máximo esperado é pequeno.** Nas amostras de log, o Images responde em 5–32 ms e o Climate em 70–750 ms. Com uma fonte muito mais rápida que a outra, o paralelismo só economiza o tempo da fonte rápida (alguns ms por consulta), enquanto a latência total é dominada pelo Climate (que consulta o InfluxDB) e pelo próprio Monitoring (desserialização e serialização de 144 medições e 20 imagens com 0,5 CPU).

**A diferença observada vem do Climate, não da forma de chamar.** Na amostra do modo `parallel`, o Climate levou 176–749 ms contra 70–146 ms no `sequential`. Com 10 VUs em laço fechado, a concorrência sobre o Climate é a mesma nos dois modos (no máximo 10 consultas em voo), então a forma de chamar não explica uma lentidão de 2 a 5 vezes no Climate. O `k6.log` do modo `parallel` mostra a vazão caindo ao longo da execução (cerca de 25 req/s nos primeiros 15 s e paradas completas entre 1 m 07 s e 1 m 09 s), padrão compatível com degradação do host. O Docker Desktop parou de responder poucos minutos depois, o que reforça essa explicação. Essa associação é inferência: a carga do host não foi medida.

**Conclusão parcial.** Com estes dados não dá para afirmar que o paralelismo piora a latência; dá para afirmar que, neste ambiente, ele não trouxe ganho mensurável e que a variação entre execuções (provavelmente do host) é maior que o ganho teórico. Uma comparação válida exige repetir os dois modos em ordem alternada e, de preferência, uma fonte com latência comparável à do Climate.

## Conclusão
- Parte A: critério "p95 paralelo < p95 sequencial" **não atendido** nesta execução única (958 ms × 502 ms). Os dois modos tiveram 0 % de falhas e respostas completas.
- Parte B: **pendente** (Docker Desktop indisponível).
- Mantém-se `ParallelFetch = true` como padrão: o paralelismo não muda o resultado da consulta e, em tese, limita a latência à fonte mais lenta quando as duas têm tempos parecidos.

## Limitações
- Uma única execução por modo, na ordem `sequential` → `parallel`, sem repetição nem intervalo de confiança; a repetição em ordem inversa não rodou.
- Tempos por fonte vêm só das últimas 60 linhas de `monitoring.log`, não de métricas agregadas; a carga do host (CPU, memória, estado do Docker Desktop) não foi registrada.
- Cliente k6, Gateway, Monitoring, fontes e InfluxDB no mesmo host, com limites de 0,5 CPU; a latência absoluta não representa um ambiente distribuído real. A amostra de temperaturas é sintética.
- O `monitoring` loga cada chamada HTTP em `Information`, o que consome CPU durante a carga nos dois modos.
- Prints da tela ainda não capturados.
