# Design: Processamento de imagens com YOLO e Tesseract

## Visão geral
O Vision é um worker: consome `ImageUploadedV1`, lê o arquivo no volume compartilhado (somente leitura), roda o pipeline `Decode → Detect (YOLO) → Ocr (Tesseract)`, grava a análise e publica o resultado via Outbox. O Images consome os resultados e atualiza o aggregate `Image`.

## Decisões (com links para ADRs)
- **ADR 0011 — YOLO em .NET com ONNX Runtime e Tesseract por processo:**
  - YOLO: `Microsoft.ML.OnnxRuntime` (CPU) com YOLO COCO pré-treinado exportado para ONNX (ex.: `yolo11n.onnx`, entrada 640×640). Pré-processamento (*letterbox*, normalização) e pós-processamento (decodificação, NMS) próprios, com `SixLabors.ImageSharp`. O arquivo `.onnx` não é versionado: `deploy/vision/download-model.ps1` baixa e confere o SHA-256; o compose o monta em `/models`.
  - OCR: binário `tesseract` (pacotes `tesseract-ocr`, `tesseract-ocr-por`, `tesseract-ocr-eng`) na imagem final, chamado via `Process` com argumentos em lista (sem shell), `stdout` como saída e timeout.
  - Alternativa **pendente de confirmação**: worker em Python (`ultralytics` + `pytesseract`) consumindo a mesma fila e os mesmos contratos JSON. Só adotar com aprovação do grupo (muda a stack).
- **Banco próprio do Vision:** a análise é dado do Vision; Inbox e Outbox exigem persistência local (regras de `messaging-rabbitmq.md`). O Images guarda uma **projeção** dos resultados para a consulta não depender do Vision estar no ar.
- **Host `Worker`:** `WebApplication` mínimo (sem endpoints de negócio) para health e métricas; Dockerfile em `AgroLens.Vision.Worker` (atualizar `structure.md`).
- **Idempotência em dois níveis:** Inbox (`MessageId` + `Consumer`) no Vision e no Images; e, no Images, estados finais que não regridem (protege contra duplicatas com `MessageId` diferente).

## Arquitetura lógica e física
```mermaid
sequenceDiagram
    participant R as RabbitMQ
    participant V as Vision Worker
    participant FS as images-data (ro)
    participant DB as postgres-vision
    participant I as Images
    R->>V: ImageUploadedV1 (prefetch 1)
    V->>DB: Inbox? já processada → ack e sai
    V->>R: ImageProcessingStartedV1 (via Outbox)
    V->>FS: lê StorageKey
    V->>V: YOLO (ONNX) → filtra classes → Tesseract
    V->>DB: analyses + inbox + outbox (1 transação)
    V->>R: ack
    R->>I: ImageAnalyzedV1 / ImageAnalysisFailedV1
    I->>I: Image.Complete / Fail (Inbox + estado final)
```
Containers: `vision` (rede `internal` + `data`, `cpus: "1.0"`, `mem_limit: 1g`, volume `images-data:/data/images:ro`, modelo em `/models:ro`), `postgres-vision`.

## Contratos
### API HTTP/gRPC
Só `/health/live`, `/health/ready`, `/metrics` (porta de dev `5004:8080`, sem rota no Gateway).
### Eventos publicados / consumidos
| Evento | Produtor → consumidor | Routing key | Campos principais |
|---|---|---|---|
| `ImageUploadedV1` | Images → Vision | `images.image-uploaded.v1` | (spec 05) |
| `ImageProcessingStartedV1` | Vision → Images | `vision.image-processing-started.v1` | `ImageId`, `StartedAt` |
| `ImageAnalyzedV1` | Vision → Images | `vision.image-analyzed.v1` | `ImageId`, `AnalysisId`, `Detections[] {ClassName, Confidence, X, Y, Width, Height}`, `OcrText`, `OcrLanguages`, `ModelName`, `ModelVersion`, `DetectDurationMs`, `OcrDurationMs`, `CompletedAt` |
| `ImageAnalysisFailedV1` | Vision → Images | `vision.image-analysis-failed.v1` | `ImageId`, `Stage` (`Load`/`Decode`/`Detect`/`Ocr`), `Reason`, `FailedAt` |

Filas: `vision.image-uploaded.v1`, `images.image-processing-started.v1`, `images.image-analyzed.v1`, `images.image-analysis-failed.v1`; todas quorum, com `.dlq`.

## Modelo de dados
**Vision:** `analyses` (`id`, `image_id` unique, `status`, `model_name`, `model_version`, `detect_ms`, `ocr_ms`, `ocr_text`, `ocr_languages`, `failure_stage`, `failure_reason`, `created_at`), `detections` (`id`, `analysis_id`, `class_name`, `confidence`, `x`, `y`, `width`, `height`), `inbox_messages`, `outbox_messages`.
**Images (projeção):** `image_detections` (`image_id`, `class_name`, `confidence`, `x`, `y`, `width`, `height`), `image_ocr_results` (`image_id` pk, `text`, `languages`, `created_at`), `inbox_messages`. Novas colunas em `images`: `processing_started_at`, `processed_at`.

## Fluxos e tratamento de falhas
- **Crash antes do commit:** mensagem não confirmada volta à fila; reprocessa do zero (sem efeito anterior persistido).
- **Crash após commit e antes do ack:** reentrega → Inbox detecta → ack sem reprocessar.
- **Falha transitória** (I/O, banco, timeout de etapa): header `x-retry-count`, republica em `vision.image-uploaded.v1.retry` (fila com TTL por mensagem: 1 s, 5 s, 25 s, cujo dead-letter devolve à fila principal; sem plugin de *delayed exchange*); após 3, DLQ + `ImageAnalysisFailedV1`.
- **Falha permanente** (arquivo ausente, formato inválido): `ImageAnalysisFailedV1` imediato.
- **`Started` depois de `Analyzed`** (fora de ordem): Images ignora, porque `Completed` é final.
- **Modelo ausente na inicialização:** `/health/ready` falha e o consumidor não inicia.
- Sessão ONNX única por processo (thread-safe); `IntraOpNumThreads` = CPUs do container.

## Segurança (escopos e policies)
Sem endpoints de negócio. Credenciais de RabbitMQ e PostgreSQL por variável de ambiente. Volume de imagens montado somente leitura. Tesseract chamado sem shell e com caminho calculado pelo servidor.

## Observabilidade (métricas, logs, traces)
`vision_analysis_duration{stage}`, `vision_analyses_total{result}`, `vision_detections_total{class}`, `vision_inbox_duplicates_total`, `outbox_pending`; profundidade de `vision.image-uploaded.v1` no Grafana (via métricas do RabbitMQ). Trace contínuo do upload à análise via `CorrelationId`/`traceparent` nos headers.

## Testes (unitário, integração, arquitetura, carga, caos)
- Unitários: pós-processamento YOLO (NMS, conversão de coordenadas do *letterbox*), filtro de classes, transições da `Analysis`; no Images, aplicação de eventos sem regressão de estado.
- Integração: Testcontainers PostgreSQL + RabbitMQ; publicar `ImageUploadedV1` com imagem de teste em `tests/fixtures/` → `ImageAnalyzedV1` com `cup`; mensagem duplicada → 1 análise.
- Arquitetura: NetArchTest (Domain sem ONNX/ImageSharp; ONNX e Tesseract só na Infrastructure).
- Caos/carga: experimento da spec.

## Riscos e alternativas descartadas
- **Licença AGPL-3.0 dos pesos Ultralytics:** aceitável para trabalho acadêmico de código aberto; registrar no ADR. Alternativa: pesos YOLOX/YOLOv5 com licença permissiva.
- **Imagem Docker grande** (Tesseract + ONNX Runtime): aceitar; medir e registrar o tamanho.
- **Wrapper NuGet do Tesseract:** descartado; depende de bibliotecas nativas específicas por SO e versão.
- **Vision gravando direto no banco do Images:** descartado; viola um banco por serviço.
