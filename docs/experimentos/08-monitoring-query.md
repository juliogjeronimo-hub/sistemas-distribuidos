# Experimento 08: consulta integrada sequencial × paralela e falha parcial do Climate

- **Spec relacionada:** `08-monitoring-query`
- **Data:** 2026-12-03 (UTC)
- **Situação:** medido. Rodada 1 (`sequential` → `parallel`) antes de o Docker Desktop cair; rodada 2 (`fault` → `parallel` → `sequential`, 15:43–15:55 UTC) depois de reiniciado. Prints da tela **pendentes** (captura manual).

## Objetivo
Medir o efeito de buscar Climate e Images em paralelo (`Monitoring:ParallelFetch = true`) contra em sequência (`false`) na latência de `GET /v1/timeline`, e verificar que a resposta degradada mantém a consulta útil quando o Climate fica fora por 30 s.

## Conceito de SD
Cliente-servidor em vários níveis e composição de serviços (*API composition*, ADR 0012): o Monitoring é servidor do navegador e cliente de Climate e Images. Tolerância a falhas parciais: uma fonte fora vira `sources.<fonte> = "unavailable"` com `200`, e não um erro da consulta inteira.

Evidência produzida: este relatório, com o `summary.json` do k6 de cada modo (reproduzível pelo script abaixo).

## Hipótese
- Com chamadas paralelas, a latência da consulta fica perto da latência da fonte mais lenta; com chamadas sequenciais, perto da soma das duas. Critério: p95 paralelo < p95 sequencial.
- Com o Climate parado, 100 % das respostas são `200` com `sources.climate = "unavailable"` e imagens presentes, sem nenhum `5xx`.

## Ambiente
- Docker Compose local (Windows, Docker Desktop), profile `dev`: `gateway`, `monitoring`, `climate`, `images`, `vision`, `influxdb:2.7`, `keycloak`, `postgres-images`, `rabbitmq` e os demais serviços de apoio. Todos no mesmo host (13,92 GB de RAM).
- Limites: `monitoring`, `climate` e `images` com `cpus: 0.5` e `mem_limit: 256m` cada.
- Monitoring: `AddStandardResilienceHandler` por fonte com timeout total de 4 s e timeout por tentativa de 2 s (retry e *circuit breaker* no padrão do pacote). `MaxImages` 200, `MatchToleranceMinutes` 10.
- Chave do experimento: `Monitoring:ParallelFetch` vem da variável `MONITORING_PARALLEL_FETCH` do compose (padrão `true`). O valor efetivo no contêiner fica em `parallel-fetch.txt` (conferido em todas as rodadas).
- Dados: janela de 1 dia, `2026-12-02T06:40:00Z` a `2026-12-03T06:40:00Z` (último dia da amostra sintética do InfluxDB, passo de 10 min): **144 medições** e **20 fotos** (11 já existentes e 9 enviadas por `bob` na rodada 1, com `capturedAt` espalhado no dia), todas em estado final antes da carga.
- Carga: k6 (`grafana/k6` em contêiner), 10 VUs, 120 s, `sleep(0.1)` entre requisições, via Gateway (`/monitoring/v1/timeline`), com token de `alice` (`viewer`, PKCE).

### Saúde do host antes de cada rodada (rodada 2)
Registrada em `host-before-*.txt` e `stats-before.txt`/`stats-after.txt`. Na rodada 1 a carga do host não foi registrada.

| Antes de | RAM livre no host | CPU dos contêineres em repouso | Climate |
|---|---|---|---|
| `fault` | não registrada | todos < 7 %, exceto `climate` 19 % (logo após o aquecimento) | `running` |
| `parallel` | 1,27 GB | todos < 7 % | `running`, `paused=false` |
| `sequential` | 0,80 GB | todos < 4 % | `running`, `paused=false` |

Nenhum contêiner perto do limite de memória (`keycloak` em 474–479 MiB de 512 MiB é o mais próximo). A RAM livre do host é baixa nas duas rodadas.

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
5. grava `docker stats` antes e depois da carga;
6. roda o k6 (`tests/load/monitoring-timeline.js`); no modo `fault`, executa `docker pause agrolens-climate` aos 60 s e `docker unpause` 30 s depois, em `try/finally` para retomar o Climate mesmo se o script falhar.

Saídas em `tests/load/results/monitoring/<modo>/` (rodada 2 em `-OutDir tests\load\results\monitoring-r2`, caminho absoluto): `summary.json`, `k6.log`, `window.txt`, `images.txt`, `seed.txt`, `warmup.txt`, `parallel-fetch.txt`, `stats-before.txt`, `stats-after.txt`, `monitoring.log`, `done.txt` e, no modo `fault`, `pause.txt`/`unpause.txt`. A pasta não é versionada.

O k6 classifica cada requisição na fase (`before` < 60 s, `during` 60–90 s, `after` ≥ 90 s) pelo instante em que ela começa; fora do modo `fault`, tudo cai em `before`. Cada resposta é contada como `ok`, `degraded_climate`, `degraded_images`, `503`, `5xx_other` ou `other`.

## Resultados

### A. Sequencial × paralelo
Aquecimento: `climate=ok images=ok`, 144 medições e 20 imagens em todas as rodadas. Todas as respostas da carga vieram com 144 medições e 20 imagens (`temperatures_returned` e `images_returned` constantes) e `sources` `ok`/`ok` (`result_before_ok` = total de requisições; `http_req_failed` = 0 %). Nenhum `503`, `5xx` ou resposta degradada.

Latência de `http_req_duration` (ms), de `summary.json`:

| Rodada | Ordem | Modo | Requisições | Vazão (req/s) | Mín. | Mediana | p95 | p99 | Máx. |
|---|---|---|---|---|---|---|---|---|---|
| 1 | 1ª | `sequential` | 3 633 | 30,2 | 20,5 | 190,8 | 502,4 | 798,5 | 1 733,4 |
| 1 | 2ª | `parallel` | 2 177 | 18,1 | 32,7 | 369,9 | 958,3 | 1 390,8 | 3 862,3 |
| 2 | 1ª | `parallel` | 4 297 | 35,7 | 17,5 | 141,6 | 394,9 | 607,2 | 1 707,4 |
| 2 | 2ª | `sequential` | 4 223 | 35,1 | 21,9 | 162,0 | 385,4 | 544,6 | 841,2 |

Tempo das chamadas às fontes nas últimas 60 linhas de `monitoring.log` (amostra pequena, logs do `HttpClient`/Polly):

| Rodada | Modo | Climate | Images |
|---|---|---|---|
| 1 | `sequential` | 70–146 ms | 5–10 ms |
| 1 | `parallel` | 176–749 ms | ~32 ms |
| 2 | `parallel` | 65–114 ms | 12–24 ms |
| 2 | `sequential` | 185–372 ms | 4–41 ms |

### B. Climate parado por 30 s (`fault`, rodada 2)
`docker pause agrolens-climate` às 15:44:43,4 UTC e `unpause` às 15:45:13,9 UTC (30,5 s). Total: 2 971 requisições, `http_req_failed` = 0 %.

| Fase | Requisições | Mediana | p95 | p99 | Máx. | `ok` | `degraded_climate` | `503` | `5xx_other` | `other` |
|---|---|---|---|---|---|---|---|---|---|---|
| before | 1 243 | 319,1 | 817,0 | 1 391,3 | 4 034,2 | 1 233 | 10 | 0 | 0 | 0 |
| during | 731 | 45,8 | 3 417,9 | 4 024,1 | 4 073,2 | 62 | 669 | 0 | 0 | 0 |
| after | 997 | 175,0 | 412,4 | 605,8 | 997,4 | 997 | 0 | 0 | 0 | 0 |

Latências em ms (`duration_<fase>` de `summary.json`).

- `images_returned` teve mínimo 20 em todas as 2 971 respostas: as respostas degradadas trouxeram as imagens completas. `temperatures_returned` teve mínimo 0, que corresponde às degradadas.
- **Deslocamento das fases.** O script dorme 60 s a partir do disparo do contêiner do k6, e o relógio do k6 começa cerca de 2 s depois. Por isso a pausa caiu por volta de 58 s no relógio do k6 (o `k6.log` para de avançar em 1 233 iterações entre 58 s e 61 s) e o `unpause` por volta de 88,5 s. As 10 degradadas em `before` são requisições iniciadas nesses ~2 s finais; as 62 `ok` em `during` são requisições iniciadas depois do `unpause`. Com o Climate pausado ele não responde, então nenhuma resposta `ok` pode ter vindo de dentro da queda.
- **Duas fases dentro da queda.** No `k6.log`, de 58 s a 77 s completaram 40 requisições (≈ 2 req/s, cada uma esperando o timeout total de 4 s, que aparece no p99/máx. de `during`). A partir de 78 s a vazão subiu para ≈ 58 req/s com o Climate ainda pausado, e a mediana de `during` caiu para 45,8 ms. O padrão é compatível com a abertura do *circuit breaker* padrão do `AddStandardResilienceHandler`, que passa a recusar a chamada ao Climate sem esperar. É inferência: o `monitoring.log` guardado cobre só o fim da execução e não mostra a transição.
- Depois do `unpause`, a fase `after` voltou a 100 % `ok` com p95 de 412 ms, na faixa das rodadas sem falha.

### Prints da tela (pendentes)
A captura precisa ser feita manualmente no navegador (`http://localhost:5000/app/`) e salva nos caminhos abaixo:

- Consulta de `alice` com tabela, gráfico SVG e cartões de fotos: ![consulta](img/08-consulta-alice.png)
- Cartão de foto com caixas de detecção e texto OCR: ![cartão](img/08-cartao-deteccoes.png)
- Formulário de envio visível para `bob`: ![envio](img/08-envio-bob.png)
- Foto `Pending` mudando para `Completed` sem recarregar: ![pendente](img/08-pending-completed.png)
- Consulta com o Climate parado (`sources.climate = "unavailable"`): ![degradado](img/08-climate-unavailable.png)

## Análise
**A diferença da rodada 1 era do host, não do modo.** O mesmo modo `parallel` foi de p95 958 ms (rodada 1, executado em 2º) para 395 ms (rodada 2, executado em 1º), e a vazão de 18,1 para 35,7 req/s. O Climate, na amostra de log, foi de 176–749 ms para 65–114 ms. Na rodada 1 o Docker Desktop caiu poucos minutos depois; na rodada 2 os contêineres estavam ociosos antes de cada carga e nenhum chegou ao limite de memória.

**Na rodada 2, os dois modos empatam.** O p95 paralelo (394,9 ms) ficou 9,5 ms (2,5 %) acima do sequencial (385,4 ms); a mediana ficou 20,4 ms abaixo (141,6 × 162,0 ms) e o p99, 62,6 ms acima (607,2 × 544,6 ms). A vazão foi praticamente igual (35,7 × 35,1 req/s). As diferenças trocam de sinal conforme o percentil.

**O ganho esperado é menor que o ruído.** O paralelismo só economiza o tempo da fonte mais rápida, o Images, que respondeu em 4–41 ms nas amostras. A variação entre rodadas do mesmo modo foi muito maior: 117 ms no p95 do `sequential` (502 → 385 ms) e 563 ms no do `parallel`. A latência total é dominada pelo Climate (que consulta o InfluxDB) e pelo próprio Monitoring (serialização de 144 medições e 20 imagens com 0,5 CPU). A mediana menor no modo paralelo é compatível com a economia do tempo do Images, mas uma única rodada não basta para separá-la da variação.

**A degradação parcial funcionou sob carga.** Durante a queda, todas as respostas foram `200`, as que dependiam do Climate vieram com `sources.climate = "unavailable"` e as 20 imagens, e não houve `503` nem `5xx`. O custo foi a latência: até o *circuit breaker* abrir, cada consulta esperou o timeout de 4 s e a vazão caiu para cerca de 2 req/s.

## Conclusão
- **Parte A (sequencial × paralelo): inconclusiva.** O critério "p95 paralelo < p95 sequencial" não foi atendido em nenhuma das duas rodadas (958 × 502 ms na rodada 1, sob degradação do host; 395 × 385 ms na rodada 2). A hipótese não é refutada porque o ganho teórico máximo neste cenário (o tempo do Images, até ~40 ms) é menor que a variação entre execuções do mesmo modo (117 ms no p95). Uma conclusão exige várias rodadas alternadas, ou fontes com latências parecidas.
- **Parte B (Climate parado por 30 s): confirmada.** 100 % de `200` durante a queda (669 degradadas e 62 `ok` após o `unpause`, explicadas pelo deslocamento das fases), 0 `503` e 0 `5xx` em 2 971 requisições, com as 20 imagens em todas as respostas. Recuperação imediata após o `unpause`.
- Mantém-se `ParallelFetch = true` como padrão: não muda o resultado da consulta, não piorou a latência de forma mensurável na rodada 2 e limita a latência à fonte mais lenta quando as duas têm tempos parecidos.

## Limitações
- Duas rodadas, uma execução por modo em cada, sem intervalo de confiança.
- Tempos por fonte vêm só das últimas 60 linhas de `monitoring.log`, não de métricas agregadas. O estado do *circuit breaker* não foi registrado.
- A carga do host não foi registrada na rodada 1; na rodada 2 só a RAM livre (CPU do host não disponível pelo `Win32_Processor`). A RAM livre ficou abaixo de 1,3 GB.
- As fases do modo `fault` são definidas pelo relógio do k6 e a pausa pelo relógio do script, com ~2 s de deslocamento entre eles.
- Cliente k6, Gateway, Monitoring, fontes e InfluxDB no mesmo host, com limites de 0,5 CPU; a latência absoluta não representa um ambiente distribuído real. A amostra de temperaturas é sintética.
- O `monitoring` loga cada chamada HTTP em `Information`, o que consome CPU durante a carga em todos os modos.
- Prints da tela ainda não capturados.
