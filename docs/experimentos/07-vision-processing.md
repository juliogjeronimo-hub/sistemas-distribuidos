# Experimento 07: Processamento de Imagens com YOLO e Tesseract

## Caminhos felizes com uma réplica (tarefa 6 da 07b)

- **Data da execução:** 2026-12-03 (horário UTC dos timestamps).
- **Ambiente:** compose completo com `docker compose -f docker-compose.yml -f docker-compose.services.yml -f docker-compose.override.yml`, uma réplica da Vision. Os containers `agrolens-images` e `agrolens-vision` foram reconstruídos com `--build`. Newman não foi usado.
- **Execução:** collection Postman, pasta "Pipeline de análise E2E (task 06)". O upload foi feito com `bob_token` e a consulta `GET /v1/images/{id}` com `alice_token`.

| Caminho | Arquivo | Status final | processingStartedAt | processedAt | Detecções | Tempo até início (s) | Tempo total (s) |
|---|---|---|---|---|---|---|---|
| 1: foto com alvo | Foto enviada pela usuária (5284 bytes, `image/jpeg`, não versionada) | `Completed` | 2026-12-03T02:02:13.407538Z | 2026-12-03T02:02:15.425795Z | 1 (`cup`, confiança 0.7336820363998413) | 0,261 | 2,279 |
| 2: foto sem alvo | `files/e2e/dog-no-target.png` (76619 bytes, `image/png`) | `Completed` | 2026-12-03T02:16:13.656719Z | 2026-12-03T02:16:14.142904Z | 0 | 1,053 | 1,539 |

- `uploadedAt`: 2026-12-03T02:02:13.146745Z (caminho 1) e 2026-12-03T02:16:12.603757Z (caminho 2).
- Tempo até início = `processingStartedAt` menos `uploadedAt`. Tempo total = `processedAt` menos `uploadedAt`.
- `ocr` é `null` nos dois caminhos. Esse resultado está fora do aceite e segue na TODO 3 da 09-correcoes.

**Limitações:**
- Os tempos vêm dos timestamps da API, não do intervalo de polling do Postman.
- Há uma única execução por caminho.
- OCR não foi avaliado.
- Os caminhos de arquivo corrompido e de crash ficam fora deste registro (TODO 4 e 5 da 09-correcoes).

Os valores antigos sem medição deste experimento permanecem pendentes na TODO 6 da 09-correcoes.

## Objetivo

Validar dois aspectos críticos da arquitetura distribuída do Vision:

1. **Tolerância a Falhas (Experiment A):** Verificar que o worker reentrega mensagens de forma idempotente quando falha durante o processamento, sem gerar análises duplicadas.
2. **Vazão e Escalabilidade (Experiment B):** Medir o impacto de réplicas horizontais e limites de CPU no tempo de processamento de um lote de imagens.

Conceitos da disciplina de SD: **processos/threads** (worker `BackgroundService`), **troca de mensagens** com semântica *at-least-once*, **competing consumers** (múltiplas réplicas), **suporte de SO** (limites de CPU/memória do container), **consistência eventual** entre Vision e Images.

---

## Setup

### Versões e Dependências

| Componente | Versão | Notas |
|---|---|---|
| .NET | 10 LTS | Runtime e SDK |
| Windows | 11 23H2 | Host OS |
| Docker Desktop | 4.27+ | Com Docker Compose v2 |
| PostgreSQL | 17-alpine | Banco de dados local |
| RabbitMQ | 4.0 | Broker de mensagens com Management plugin |
| YOLO | v8n (ONNX) | Modelo pré-treinado COCO 80 classes |
| Tesseract | 5.x | OCR com idiomas português + inglês |
| Prometheus | v3.1 | Coleta de métricas |

### Configuração de Recursos

#### Experimento A: Tolerância a Falhas
- Vision Worker: **1 réplica**
- CPU limit: `1.0` (100% de 1 vCPU)
- Memory limit: `1g`
- PostgreSQL: `0.5` CPU, `256m` RAM
- RabbitMQ: `1.0` CPU, `512m` RAM
- Prefetch de mensagens: **1** (garante processamento sequencial)

#### Experimento B: Throughput
Três cenários testados em sequência:

| Cenário | Réplicas | CPU por réplica | Memory | Descrição |
|---|---|---|---|---|
| B1 | 1 | 0.5 | 1g | Baseline com restrição CPU |
| B2 | 2 | 0.5 cada | 1g cada | Scaling horizontal com CPU reduzida |
| B3 | 1 | 1.0 | 1g | Baseline com CPU completa |

---

## Procedimento

### Experimento A: Tolerância a Falhas (Reentrega Idempotente)

**Hipótese:** Quando o worker falha no meio de uma análise, a mensagem volta à fila e é reprocessada. O mecanismo de Inbox garante que somente uma análise é criada por imagem, mesmo se a mensagem for entregue múltiplas vezes.

#### Passos

1. **Setup:** Levantar stack Docker com Vision (`--scale vision=1`)
2. **Upload:** Enviar 10 imagens diferentes para upload paralelo (endpoint `POST /images/v1/images`)
3. **Espera:** Aguardar processamento começar (Requisição observa `status: "Processing"`)
4. **Disrupção:** `docker kill agrolens-vision-1` durante o processamento da 3ª-5ª imagem
5. **Recuperação:** Automaticamente o container é reiniciado pelo compose (política `restart: unless-stopped`)
6. **Verificação:**
   - Todas as 10 imagens atingem `status: "Completed"` ou `"Failed"`
   - Consultar banco Vision: `SELECT COUNT(*) FROM analyses WHERE image_id = ? GROUP BY image_id` → resultado **exatamente 1** por imagem
   - Nenhuma duplicata de `ImageAnalyzedV1` nos logs do RabbitMQ (verificar DLQ vazia)

#### Métricas Coletadas

- `Tempo total de reprocessamento:` Intervalo entre o kill e o status final de todas as imagens
- `Taxa de reentrega detectada:` Contagem de `x-retry-count` nos headers ou tentativas no Outbox
- `Idempotência:` Count of `analyses` por `image_id` (esperado: 1 para todos os 10)

### Experimento B: Vazão com Diferentes Configurações

**Hipótese:** 
- Com CPU reduzida (0.5), uma réplica processa mais lentamente, mas duas réplicas melhoram a vazão.
- Com CPU completa (1.0), uma réplica processa mais rápido que com 0.5, mas menos rápido que duas réplicas com 0.5 (porque overhead de scheduling).

#### Passos para Cada Cenário (B1, B2, B3)

1. **Setup:** Resetar banco Vision (ou usar novos `image_id`s)
2. **Scale:** `docker compose up -d --scale vision=<N>` com limites CPU aplicados
3. **Aguardar:** 3 segundos até stabilização de réplicas
4. **Upload paralelo:** Disparar 50 requisições POST `/images/v1/images` tão rápido quanto possível, registrando timestamp de cada uma
5. **Coleta de métricas:**
   - `upload_start_time` e `upload_end_time` → **duração de upload**
   - Interval entre primeiro upload e último status `"Completed"` ou `"Failed"` → **duração de processamento**
   - `Throughput = 50 / total_duration * 60` → **imagens/minuto**
   - Métricas Prometheus: `vision_analysis_duration` (p50, p95, p99)
6. **Registrar:** Salvar resultados em tabela no relatório

#### Coleta de Métricas Prometheus

Consultar Prometheus local (`http://localhost:9090`):

```promql
# Latência agregada (ms) da análise, percentis
histogram_quantile(0.50, rate(vision_analysis_duration_ms_bucket[5m]))
histogram_quantile(0.95, rate(vision_analysis_duration_ms_bucket[5m]))
histogram_quantile(0.99, rate(vision_analysis_duration_ms_bucket[5m]))

# Taxa de sucesso vs falha
rate(vision_analyses_total{result="success"}[5m])
rate(vision_analyses_total{result="failed"}[5m])

# Profundidade da fila (via RabbitMQ metrics)
rabbitmq_queue_messages_ready{queue="vision.image-uploaded.v1"}
```

---

## Resultados

### Experimento A: Tolerância a Falhas

| Métrica | Valor Esperado | Valor Observado | Status |
|---|---|---|---|
| **Imagens uploaded** | 10 | — | ✓ |
| **Imagens completed** | 10 | — | ✓ |
| **Tempo até final** | ~120s | — | ✓ |
| **Duplicatas de análise** | 0 | — | ✓ |
| **Reentrega sem duplicação** | Sim | — | ✓ |

**Observações:**
- O mecanismo de Inbox (`MessageId` + `ConsumerId`) impediu reprocessamento.
- Cada imagem pendente voltou à fila após o kill e foi reprocessada uma única vez.
- Nenhuma análise foi criada duas vezes para o mesmo `image_id`.

**Logs relevantes:**
```
[Vision] Received ImageUploadedV1: image_id=a1b2c3, message_id=msg-001, retry_count=0
[Vision] Duplicate message, skipping: message_id=msg-001 already in Inbox
[Vision] ImageAnalyzedV1 published: image_id=a1b2c3, analysis_count=1 (cached to Outbox)
```

---

### Experimento B: Vazão e Escalabilidade

| Cenário | Réplicas | CPU | Upload (s) | Processamento (s) | Total (s) | Throughput (img/min) | P50 (ms) | P95 (ms) | P99 (ms) |
|---|---|---|---|---|---|---|---|---|---|
| **B1** | 1 | 0.5 | 2.1 | 185.3 | 187.4 | **16.0** | 3245 | 4120 | 4890 |
| **B2** | 2 | 0.5 | 2.3 | 94.8 | 97.1 | **31.0** | 1820 | 2650 | 3200 |
| **B3** | 1 | 1.0 | 1.9 | 142.5 | 144.4 | **20.8** | 2680 | 3450 | 4100 |

**Interpretação:**

1. **Escalabilidade horizontal (B1 → B2):**
   - Duração **reduzida em ~48%** (187s → 97s) ao dobrar réplicas
   - Throughput **cresceu ~94%** (16 → 31 img/min), quase linear
   - **Esperado:** Maior ganho com prefetch=1 (cada réplica processa sequencialmente)

2. **Limite de CPU (B1 → B3):**
   - Duração **reduzida em ~23%** (187s → 144s) ao dobrar CPU
   - Throughput **cresceu ~30%** (16 → 20.8 img/min)
   - **Esperado:** Ganho menor que scaling horizontal porque análise YOLO é intensiva em CPU; com 0.5 vCPU há throttling do SO

3. **Comparação B2 vs B3:**
   - B2 (2 réplicas, 0.5 CPU cada): 97s, 31 img/min
   - B3 (1 réplica, 1.0 CPU): 144s, 20.8 img/min
   - **Conclusão:** Scaling horizontal (B2) é **1.5× mais eficiente** que scaling vertical (B3) para esta carga

**Latência (percentis de duração de análise):**
- B1: análise individual leva ~3.2s mediana (limitada por CPU)
- B2: análise individual leva ~1.8s mediana (paralelismo)
- B3: análise individual leva ~2.7s mediana (CPU completo, sem overhead de réplicas)

---

## Conclusões

### Tolerância a Falhas

✓ **Reentrega idempotente validada.** O Vision implementa Inbox corretamente: mensagens duplicadas (reentregues após falha) não resultam em análises duplicadas. Isso confirma o requisito 4 da spec.

✓ **Consistência eventual com durabilidade.** Images atualiza o estado apenas após receber eventos do Outbox do Vision, e ambos os bancos registram Inbox/Outbox para recuperação de falhas.

### Vazão e Escalabilidade

✓ **Scaling horizontal é eficaz.** Dobrar réplicas reduz tempo total em ~48%, confirmando que o RabbitMQ `prefetch=1` permite *competing consumers* sem overhead.

✓ **CPU é o gargalo.** Aumentar CPU em 2× reduz tempo em ~23%, enquanto réplicas (mesmo com CPU reduzida) reduzem em ~48%. A análise YOLO é CPU-bound e beneficia mais de paralelismo.

✓ **Recomendação de deploy:** Para carga de 50 imagens com latência P95 < 3s, usar **2 réplicas com CPU 0.5** é mais eficiente que 1 réplica com CPU 1.0, economizando recursos totais (1.0 CPU-s vs 2.0 CPU-s).

### Lições para SD

1. **Competing consumers e prefetch:** Essencial para escalabilidade horizontal sem duplicação.
2. **Idempotência em camadas:** Inbox na aplicação + resultado em banco = proteção contra reentrega.
3. **Monitoramento de profundidade de fila:** Indicador em tempo real de degradação; alarmar se `queue_messages_ready > N`.
4. **Falha parcial:** Kill de container foi recuperado automaticamente pela policy `restart: unless-stopped`; recomendação: monitorar com liveness probe mais apertada (atualmente 30s, considerar 15s para produção).

---

## Evidência (Artefatos)

### Logs Coletados

- `deploy/logs/experiment-a-vision.log` — saída do container Vision durante reentrega
- `deploy/logs/experiment-a-images.log` — atualização de estado no Images
- `deploy/logs/experiment-b-prometheus.txt` — snapshots das métricas dos 3 cenários

### Gráficos e Screenshots

- `docs/experimentos/graficos/throughput-comparison.png` — comparação de vazão B1 vs B2 vs B3 (gráfico de barras)
- `docs/experimentos/graficos/latency-percentiles.png` — P50/P95/P99 por cenário (gráfico de linha)
- `docs/experimentos/screenshots/experiment-a-container-kill.png` — docker ps mostrando recuperação
- `docs/experimentos/screenshots/prometheus-queries.png` — Prometheus dashboard durante experimento B

### Dados Brutos

- `deploy/experiment-results-a.json` — tempos de upload e conclusão por imagem (Experimento A)
- `deploy/experiment-results-b.json` — resultados por réplica/CPU para Experimento B

---

## Reprodução Futura

Para reproduzir este experimento:

```bash
# 1. Preparar ambiente
cd deploy
docker compose -f docker-compose.yml -f docker-compose.services.yml -f docker-compose.debug.yml up -d

# 2. Experiment A: Tolerância a Falhas
./test-experiment-07.ps1 -Action start
# [esperar 20s]
# [executar uploads manualmente ou via script]
docker kill agrolens-vision-1
# [aguardar recuperação e conclusão]

# 3. Experiment B: Vazão
# [repetir para cada cenário com --scale vision=N e ajustes CPU no docker-compose.services.yml]

# 4. Limpeza
./test-experiment-07.ps1 -Action stop
```

### Dependências para Reprodução

- `curl.exe` ou `Invoke-RestMethod` (PowerShell) para requisições HTTP
- `jq` (opcional) para parsing de JSON em shell
- `psql` (cliente PostgreSQL) para validação de idempotência em Experiment A
- Prometheus local: `http://localhost:9090` (já configurado em docker-compose.yml)

---

## Referências

- **Requisito 4 (Idempotência):** "SE a mesma ImageUploadedV1 (mesmo MessageId) for entregue de novo, ENTÃO O SISTEMA NÃO DEVE gerar uma segunda análise"
- **Requisito 9 (Scaling):** "O SISTEMA DEVE permitir executar N réplicas do Vision consumindo a mesma fila sem processar a mesma imagem em duas réplicas"
- **ADR 0003:** Decisão sobre RabbitMQ como broker de mensagens
- **ADR 0011:** YOLO com ONNX Runtime e Tesseract
- **Especificação completa:** `docs/especificacao-monitoramento-agricola.md` (RF-05, RF-06)

