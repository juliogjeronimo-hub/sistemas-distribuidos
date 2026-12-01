# Progresso da fase 07: processamento de imagens com YOLO e Tesseract (WIP)

Documento de situação da spec `07-vision-processing`. Atualizado na pausa do trabalho, antes da conclusão da tarefa 3.

## Concluído

| Tarefa | Commit | Resultado |
|---|---|---|
| 0. Mapear caminhos e obter o modelo | `2a4af7c` | Script `deploy/vision/download-model.ps1` baixa o YOLOv8n COCO com URL e SHA-256 fixos. Tamanho e hash conferidos. `deploy/vision/models/` no `.gitignore`. |
| 1. Contratos de resultado | `6009190` | `ImageProcessingStartedV1`, `ImageAnalyzedV1` e `ImageAnalysisFailedV1` em `BuildingBlocks.Contracts`, com `RoutingKey`. |
| 2. Esqueleto Vision + domínio | `0e195ab` | Projetos `AgroLens.Vision.{Domain,Application,Infrastructure,Worker}`. Aggregate `Analysis` com `Detection` e `OcrResult`. `DetectionPolicy` filtra por classe e confiança mínima. 23 testes unitários passando. |

## Em andamento

**3. Detector YOLO (ONNX)**: status `in_progress` em `tasks.md`. A execução foi interrompida (sub-agente cancelado) antes da conclusão.

Arquivos já criados, sem commit:

- `src/Vision/AgroLens.Vision.Application/Ports/IObjectDetector.cs` (porta)
- `src/Vision/AgroLens.Vision.Infrastructure/Detection/OnnxYoloDetector.cs`
- `src/Vision/AgroLens.Vision.Infrastructure/Detection/YoloPostProcessor.cs`
- `src/Vision/AgroLens.Vision.Infrastructure/Detection/Letterbox.cs`
- `src/Vision/AgroLens.Vision.Infrastructure/Detection/OnnxYoloOptions.cs`
- `src/Vision/AgroLens.Vision.Infrastructure/Detection/CocoClassNames.cs`
- `tests/vision/AgroLens.Vision.Domain.UnitTests/YoloPostProcessorTests.cs`
- Ajustes em `AgroLens.Vision.Infrastructure.csproj`, `AgroLens.Vision.Domain.UnitTests.csproj` e `src/Vision/AgroLens.Vision.Worker/appsettings.json`

Pendências desta tarefa:

- Rodar `dotnet test` dos unitários do Vision. Ainda não foi rodado: o código existe, mas não há prova de que compila nem de que os testes passam.
- Confirmar o pós-processamento (NMS e mapeamento de coordenadas) com o tensor sintético.
- Marcar `[x]` em `tasks.md` e fazer o commit `feat(vision): adiciona detector yolo com onnx runtime`.

## Pendente

| Tarefa | Requisitos | Observação |
|---|---|---|
| 4. OCR Tesseract | 3, 6 | Porta `ITextRecognizer` e `TesseractCliRecognizer` com `ArgumentList`, timeout e `stdout`. |
| 5. Pipeline e consumidor | 1, 4, 5, 6, 7, 9 | Handler de análise, consumidor RabbitMQ com Inbox, retry e DLQ, EF Core, migration e Outbox. Tarefa maior, pode ser dividida. |
| 6. Dockerfile e compose | 9, 10 | Imagem com Tesseract, serviços `vision` e `postgres-vision`, limites de CPU e memória, job no Prometheus. |
| 7. Images consome resultados | 8 | Consumidores dos três eventos no Images, tabelas de detecções e OCR, testes de ordem e duplicata. |
| 8. Subir e validar | 1, 2, 3, 5, 8, 9 | Depende do compose funcionando com imagens reais. |
| 9. Integração e arquitetura | 4, 7 | Testcontainers e NetArchTest. |
| 10. ADR 0011 | 2, 3 | Inclui a licença AGPL-3.0 do modelo e a alternativa em Python. |
| 11. Experimento e relatório | 4, 9 | Reentrega com `docker kill` e vazão com réplicas e CPU limitada. |
| 12. Fechamento | | Resumo final e commit de encerramento. |

## Riscos e observações

- **Shell instável:** várias execuções de PowerShell retornaram saída vazia ou com exit code -1. Resultados de build e teste precisam ser confirmados em nova execução.
- **Classes do modelo:** o ONNX não traz metadados de classes. `potted plant` (índice 58) e `cup` (índice 41) foram conferidos só pela ordem COCO padrão.
- **Licença:** o modelo é AGPL-3.0. Isso precisa constar no ADR 0011.
- **Status não commitado:** `tasks.md` tinha edições de status das tarefas 0 a 2 que ainda não estavam no histórico. Foram incluídas neste commit WIP.
- **Decisão D1:** se o modelo não rodar no ambiente, a tarefa 3 vira `[!]` e a execução para. Não há troca de linguagem sem aprovação.
