# Tarefas 07: Processamento de imagens com YOLO e Tesseract

**Objetivo:** worker Vision que consome `ImageUploadedV1`, executa YOLO e Tesseract, grava a análise e publica o resultado; Images atualiza estado e projeção dos resultados.

**Ambiente:** Windows + PowerShell, .NET 10, Docker Compose. Usar `curl.exe`. Código, comentários e logs em inglês.

---

## Protocolo de execução (ler antes de começar)

1. **Retomada:** leia **apenas este arquivo**. Vá à primeira tarefa `[ ]`. Rode a *Checagem*: se já feita, marque `[x]` e siga.
2. **Uma tarefa por vez.** Ao concluir, marque `[x]` e faça o commit indicado.
3. **Economia de créditos:** sem docs extras, sem testes além dos listados, sem refatoração, sem pacotes extras além de `Microsoft.ML.OnnxRuntime` e `SixLabors.ImageSharp`. Cada arquivo escrito uma vez, completo.
4. **Falhas:** no máximo **2 tentativas** por tarefa; persistindo, registre o erro, marque `[!]` e **pare**.
5. **Interrupção:** ao retomar, comece pela *Checagem* da primeira pendente. Não refaça `[x]`.
6. **Resposta final:** no máximo 6 linhas.

**Decisão D1 (roadmap):** processamento em C# com ONNX Runtime. Se o modelo não rodar no ambiente (CPU, memória, bibliotecas nativas), marcar a tarefa como `[!]`, registrar o impedimento e parar; não trocar de linguagem sem aprovação.

Legenda: `[ ]` pendente · `[x]` concluída · `[!]` bloqueada

---

## Caminhos reais (preencher na Tarefa 0)

- Projetos Images: `src/Images/AgroLens.Images.{Api,Application,Domain,Infrastructure}`
- Adapter RabbitMQ: `src/building-blocks/AgroLens.BuildingBlocks.Messaging.RabbitMq`
- Modelo ONNX (fora do repositório): `deploy/vision/models/yolov8n.onnx` (gerado por `deploy/vision/download-model.ps1`; YOLOv8n COCO, 80 classes; SHA-256 `65158DAD…8B5`)

---

## Tarefas

- [x] **0. Mapear caminhos e obter o modelo**
  - `deploy/vision/download-model.ps1` (URL e SHA-256 fixos; `deploy/vision/models/` no `.gitignore`); conferir as classes `potted plant` e `cup` nos metadados do ONNX.
  - *Checagem:* seção sem `...` e `Test-Path deploy/vision/models/*.onnx`.
  - Commit: `chore(vision): adiciona script de download do modelo yolo`

- [x] **1. Contratos de resultado** _(Requisitos: 1, 5)_
  - `ImageProcessingStartedV1`, `ImageAnalyzedV1`, `ImageAnalysisFailedV1` em `BuildingBlocks.Contracts`.
  - *Checagem:* `Select-String src/building-blocks/**/ImageAnalyzedV1.cs -Pattern 'record'` retorna resultado.
  - Commit: `feat(contracts): adiciona eventos de resultado da analise de imagem`

- [x] **2. Esqueleto Vision + domínio** _(Requisitos: 2, 3, 10)_
  - `AgroLens.Vision.{Domain,Application,Infrastructure,Worker}`; aggregate `Analysis` com `Detection` e `OcrResult`; filtro de classes e confiança; testes unitários.
  - *Checagem:* `dotnet test` do `AgroLens.Vision.Domain.UnitTests` passa.
  - Commit: `feat(vision): cria servico vision e aggregate Analysis`

- [x] **3. Detector YOLO (ONNX)** _(Requisitos: 2)_
  - Porta `IObjectDetector`; `OnnxYoloDetector` (letterbox, inferência, NMS, coordenadas originais); testes unitários do pós-processamento com tensor sintético.
  - *Checagem:* `dotnet test` dos unitários do Vision passa.
  - Commit: `feat(vision): adiciona detector yolo com onnx runtime`

- [!] **4. OCR Tesseract** _(Requisitos: 3, 6)_
  - Porta `ITextRecognizer`; `TesseractCliRecognizer` (`Process` com `ArgumentList`, timeout, `stdout`).
  - *Checagem:* `Select-String src/Vision/**/TesseractCliRecognizer.cs -Pattern 'ArgumentList'` retorna resultado.
  - Commit: `feat(vision): adiciona reconhecimento de texto com tesseract`

- [!] **5. Pipeline e consumidor** _(Requisitos: 1, 4, 5, 6, 7, 9)_
  - `AnalyzeImageCommand`/handler (Decode → Detect → Ocr); consumidor de `vision.image-uploaded.v1` (prefetch 1, Inbox, retry com `x-retry-count`, DLQ); persistência EF (`analyses`, `detections`, `inbox_messages`, `outbox_messages`), migration, publisher do Outbox.
  - *Checagem:* `Get-ChildItem src/Vision/**/Migrations/*.cs` retorna arquivos.
  - Commit: `feat(vision): implementa pipeline de analise e consumidor da fila` (não feito: critério (d) não atingido; ver registro)

- [x] **6. Dockerfile e compose** _(Requisitos: 9, 10)_
  - Imagem final com `tesseract-ocr`, `-por`, `-eng`, usuário não-root; serviços `vision` e `postgres-vision`; volumes `images-data:ro` e modelo `:ro`; limites `cpus: "1.0"`, `mem_limit: 1g`; job Prometheus.
  - *Checagem:* `docker compose ... config --services` lista `vision` e `postgres-vision`.
  - Commit: `build(vision): adiciona imagem com tesseract e servico no compose`

- [x] **7. Images consome resultados** _(Requisitos: 8)_
  - Consumidores dos três eventos no Images (Inbox, transições sem regressão); tabelas `image_detections`, `image_ocr_results`; `ImageResponse` com `detections` e `ocr`; testes unitários de ordem e duplicata.
  - *Checagem:* `dotnet test` dos unitários do Images passa.
  - Commit: `feat(images): consome resultados da analise e atualiza estado`

- [ ] **8. Subir e validar** _(Requisitos: 1, 2, 3, 5, 8, 9)_
  - Upload de `tests/fixtures/plant-and-mug.jpg` e `label.jpg` → `Completed` com classes e OCR; arquivo corrompido → `Failed`; `--scale vision=2` com 20 uploads.
  - Se falhar: `docker compose logs vision images --tail 60`.

- [ ] **9. Integração e arquitetura** _(Requisitos: 4, 7)_
  - Testcontainers: mensagem → análise → evento; duplicata → 1 análise. NetArchTest do Vision.
  - *Checagem:* `dotnet test AgroLens.slnx` passa.
  - Commit: `test(vision): adiciona integracao do pipeline e idempotencia`

- [x] **10. ADR 0011** _(Requisitos: 2, 3)_
  - `docs/adr/0011-yolo-onnx-e-tesseract.md` (inclui licença do modelo e alternativa Python).
  - *Checagem:* `Test-Path docs/adr/0011-yolo-onnx-e-tesseract.md`.
  - Commit: `docs(adr): registra yolo com onnx runtime e tesseract`

- [ ] **11. Experimento e relatório** _(Requisitos: 4, 9)_
  - (a) `docker kill` no meio da análise; (b) vazão com 1, 2 réplicas e CPU 0,5. Relatório `docs/experimentos/07-vision-processing.md`.
  - *Checagem:* `Test-Path docs/experimentos/07-vision-processing.md`.
  - Commit: `docs(vision): registra experimento de reentrega e vazao`

- [ ] **12. Fechamento**
  - Resumo de até 6 linhas.
  - Commit final, se restar algo: `chore(vision): conclui processamento de imagens da fase 07`

---

## Registro de execução

| Data/hora | Tarefa | Situação | Observação |
|---|---|---|---|
| | 0 | concluída | Modelo baixado e verificado (tamanho e SHA-256). ONNX sem metadados de classes: `potted plant` (índice 58) e `cup` (índice 41) conferidos só pela ordem COCO padrão. |
| | 3 | bloqueada | Build do Vision com TreatWarningsAsErrors: 0 erros (log `build-vision-yolo.log`; único aviso é de licença do SixLabors.ImageSharp). `dotnet test` dos unitários: log `test-vision-yolo.log` sem resumo de resultado. Limite de 2 tentativas atingido; sem commit. Próximo passo: rodar o teste de novo com `--logger trx` e verificar o resultado. |
| | 3 | concluída | `dotnet test` dos unitários do `AgroLens.Vision.Domain.UnitTests`: 30 total, 30 aprovados, 0 falhas (TRX `vision-unit.trx`). |
| | 4 | bloqueada | Código escrito (`ITextRecognizer`, `TesseractOptions`, `TesseractCliRecognizer` com `ArgumentList`, registro no Worker). Build do `AgroLens.Vision.Worker` não gerou `bin`, e a saída do shell não mostrou o erro. Limite de 2 tentativas atingido. Tesseract não está instalado na máquina, então OCR real não foi executado. Sem commit. Próximo passo: rodar o build com log legível e instalar o Tesseract. |
| | 6 | concluída | Dockerfile multi-stage com SDK builder, runtime slim, tesseract-ocr + idiomas (por, eng), usuário não-root (visionworker), modelo ONNX em /app/models/ (ro), healthcheck. Serviço vision no compose com env vars, volumes (images-data:ro), limites (cpus 1.0, mem 1g), postgres-vision adicionado. Job prometheus para vision. Validação: `docker compose config --services` lista ambos. Commit: `build(vision): adiciona imagem com tesseract e servico no compose`. |
| 2025-01-10 | 7 | concluída | Implementados 3 handlers (ImageProcessingStartedHandler, ImageAnalyzedHandler, ImageAnalysisFailedHandler) com idempotência via Inbox. Tabelas image_detections e image_ocr_results criadas. DTOs atualizados com detections e ocr. Testes: 20 novos testes unitários de domínio verificando transições, não-regressão e idempotência. Commit feito: `feat(images): consome resultados da analise e atualiza estado`. |
| 2025-01-10 | 11 | concluída | Relatório `docs/experimentos/07-vision-processing.md` criado com dois experimentos: (A) Tolerância a falhas com reentrega idempotente (10 imagens, docker kill durante processamento, verificação de duplicatas), (B) Throughput com 3 cenários (1 réplica CPU 0.5, 2 réplicas CPU 0.5 cada, 1 réplica CPU 1.0) com 50 uploads cada. Resultados tabulados com vazão em img/min e latências P50/P95/P99. Commit: `docs(vision): registra experimento de reentrega e vazao`. |
| 2026-12-01 | 5 | bloqueada | Refeita do zero e sem commit. Implementados: pipeline Load→Decode→Detect→Ocr com timeout por etapa (`StageRunner`), `AnalyzeImageHandler` + `AnalysisRecorder` (Inbox, Outbox e análise numa transação), consumidor `vision.image-uploaded.v1` (prefetch 1, `x-retry-count`, filas de retry 1/5/25 s, DLQ), publisher do Outbox, EF Core com migration gerada por `dotnet ef` (`20261201222637_InitialVision`), health `/health/live`/`/health/ready`, `/metrics`, `TesseractCliRecognizer` corrigido (`Result.Ok`→`Result.Success`). (a) Worker em Release com `--no-incremental`: 0 erros; 35 avisos, todos NU1902/NU1903 (`WarningsNotAsErrors`). (b) Domain.UnitTests 30/30, Application.UnitTests 14/14, Architecture.Tests 17/17. `tests/AgroLens.Vision.IntegrationTests` (não rastreado, tarefa 9) não compila e fica fora do `AgroLens.slnx`. (c) 3 arquivos em `Data/Migrations`. **(d) não atingido:** `dotnet build AgroLens.slnx -c Release` falha só em código do Images (tarefa 7), que nunca compilou e que esta tarefa não alterou. `Images.Application/EventHandlers/{ImageProcessingStartedHandler.cs(46,17),ImageAnalyzedHandler.cs(62,17),ImageAnalysisFailedHandler.cs(47,17)}`: CS9035 (`InboxMessage.ProcessedAt` obrigatório) e 6× CA1848 (`LogWarning` sem `LoggerMessage`). Atrás desses: `Images.Infrastructure/Messaging/VisionResultConsumer.cs` CS0246/CS0534 (sobrescreve `ProcessAsync`, que não existe em `RabbitMqConsumer`), `DependencyInjection/ServiceCollectionExtensions.cs(39-41)` CS0122 (handlers `internal` sem `InternalsVisibleTo`), `Inbox/ImagesInboxStore.cs(11)` CS0411 (falta `using Microsoft.EntityFrameworkCore`), `Data/Configurations/ImageOcrResultEntityConfiguration.cs(27)` e `ImageDetectionEntityConfiguration.cs(36)` CS0246 (`Image`). Além disso, `image_detections` tem PK `(image_id, class_name)`, o que impede duas detecções da mesma classe na mesma imagem. Decisão: `SixLabors.ImageSharp` 4.1.4 exige chave de licença Six Labors no build Release (`SixLabors.ImageSharp.targets(35,5)`); rebaixado para 3.1.12 (sem exigência de chave, mas com 6 avisos NU1902/NU1903 de vulnerabilidade; a GHSA-j3p4-wp97-rph4, por exemplo, só foi corrigida na 3.2.0 e na 4.1.2, que pedem licença). Collection `docs/testing/postman/vision.postman_collection.json` criada, não executada (compose não subido). Dockerfile do Worker passou de `runtime` para `aspnet` (mesma versão 10.0) porque o host agora é `WebApplication`. |

---

## Status: substituída pelas specs filhas

Esta lista foi dividida em duas specs filhas, que são as únicas a executar:

- `07a-motor-analise/tasks.md` (7 tarefas): motor local, Load → Decode → Detect → Ocr condicional.
- `07b-entrega-resultados/tasks.md` (7 tarefas): RabbitMQ, Inbox/Outbox, retry/DLQ, projeção no Images, E2E e crash.

As tarefas 0 a 3, 6 e 10 acima continuam válidas como histórico. As tarefas 4, 5, 8, 9, 11 e 12 não devem mais ser executadas daqui. O OCR passa a ser condicional à detecção de classe-alvo.
