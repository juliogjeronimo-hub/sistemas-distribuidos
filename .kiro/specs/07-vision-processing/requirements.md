# Requisitos: Processamento de imagens com YOLO e Tesseract

> **Pré-requisito:** spec `05-images-ingestion` (evento `ImageUploadedV1`, volume `images-data`, adapter RabbitMQ, aggregate `Image` com transições). A `08` exibe os resultados produzidos aqui.

## Contexto
RF-05 e RF-06 da especificação: após o envio, um serviço processa a imagem em segundo plano com um **YOLO pré-treinado** (modelo COCO, 80 classes) e depois com o **Tesseract** (OCR). Os resultados ficam associados ao identificador da imagem e o estado passa por `Pending → Processing → Completed | Failed`. A precisão não é o foco; integração e arquitetura são.

Novo serviço **Vision** (`AgroLens.Vision.{Domain,Application,Infrastructure,Worker}`), com banco próprio `postgres-vision` (análises, Inbox e Outbox). O Images consome os eventos de resultado e mantém a projeção usada na consulta.

## Conceito de SD exercitado
- **Tópico da disciplina:** processos e threads (worker separado, `BackgroundService`, paralelismo controlado por `prefetch`); troca de mensagens com semântica *at-least-once* e consumidor idempotente (Inbox); *competing consumers* (várias réplicas na mesma fila); suporte de SO (limites de CPU e memória do container sobre uma carga intensiva de CPU); consistência eventual entre Vision e Images.
- **Premissas do modelo de sistema:** o worker pode cair no meio de uma análise; mensagens podem ser reentregues; o processamento leva segundos e varia com a CPU disponível.

## Requisitos (EARS)
1. QUANDO receber `ImageUploadedV1` da fila `vision.image-uploaded.v1`, O SISTEMA DEVE publicar `ImageProcessingStartedV1`, executar YOLO e depois Tesseract sobre o arquivo indicado por `StorageKey` e publicar `ImageAnalyzedV1`.
2. O SISTEMA DEVE registrar, por detecção, `ClassName`, `Confidence` e `BoundingBox` (`x`, `y`, `width`, `height` em pixels da imagem original), mantendo apenas as classes de `Vision:Classes` (inicialmente `potted plant` e `cup`) com confiança ≥ `Vision:MinConfidence` (padrão 0,25).
3. O SISTEMA DEVE registrar do OCR o `Text` reconhecido (pode ser vazio), `Languages` (padrão `por+eng`) e `DurationMs`; e da análise o `ModelName`, a versão do modelo e a duração de cada etapa.
4. SE a mesma `ImageUploadedV1` (mesmo `MessageId`) for entregue de novo, ENTÃO O SISTEMA NÃO DEVE gerar uma segunda análise nem um segundo `ImageAnalyzedV1`.
5. SE o arquivo não existir ou não puder ser decodificado, ENTÃO O SISTEMA DEVE publicar `ImageAnalysisFailedV1` com `Stage` e `Reason` e confirmar a mensagem (falha permanente, sem retry).
6. SE uma etapa exceder `Vision:StageTimeoutSeconds` (padrão 60) ou ocorrer falha transitória, ENTÃO O SISTEMA DEVE reprocessar até 3 vezes com backoff e, depois, enviar a mensagem à DLQ e publicar `ImageAnalysisFailedV1`.
7. O SISTEMA DEVE confirmar (ack) a mensagem somente após gravar, na mesma transação, a análise, o registro no Inbox e o evento de resultado no Outbox.
8. QUANDO o Images receber `ImageProcessingStartedV1`, `ImageAnalyzedV1` ou `ImageAnalysisFailedV1`, O SISTEMA DEVE aplicar a transição de estado correspondente e gravar detecções e OCR; eventos fora de ordem ou repetidos NÃO DEVEM regredir o estado (`Completed`/`Failed` são finais).
9. O SISTEMA DEVE permitir executar N réplicas do Vision (`docker compose up --scale vision=N`) consumindo a mesma fila sem processar a mesma imagem em duas réplicas ao mesmo tempo (ack manual + `prefetch = 1`).
10. O SISTEMA DEVE expor `/health/live`, `/health/ready` (banco, broker e modelo carregado) e `/metrics`.

## Critérios de aceite
- [ ] Foto com vaso e caneca → `Completed` com as duas classes detectadas e bounding boxes; foto com texto impresso → OCR não vazio.
- [ ] Arquivo corrompido → `Failed` com `Stage = Decode`.
- [ ] Reenviar manualmente a mesma mensagem (RabbitMQ Management) não altera o número de análises nem de eventos.
- [ ] Com `--scale vision=2`, 20 uploads terminam `Completed` e nenhuma imagem tem duas análises.
- [ ] `GET /images/v1/images/{id}` mostra `Pending`/`Processing` enquanto a análise não termina.
- [ ] Testes de domínio, integração (Testcontainers PostgreSQL + RabbitMQ, com YOLO e Tesseract reais na imagem de teste) e arquitetura passam.

## Evidência / experimento
- **Hipótese:** (a) matar o worker no meio de uma análise causa reentrega, mas não resultado duplicado; (b) a vazão cresce com réplicas e cai com limite de CPU, porque a inferência é limitada por CPU.
- **Procedimento:** (a) enviar 10 fotos, `docker kill` no Vision durante a 3ª análise, religar e conferir análises por imagem; (b) enviar 30 fotos com `vision=1`, `vision=2` e `vision=1` com `cpus: "0.5"`, medindo tempo total e p95 de `vision_analysis_duration`.
- **Métrica de sucesso:** (a) exatamente 1 análise e 1 `ImageAnalyzedV1` efetivo por imagem; (b) tabela de vazão nos três cenários, com explicação.
- **Relatório:** `docs/experimentos/07-vision-processing.md`

## Fora de escopo
- Treinar ou ajustar o modelo; GPU.
- OCR por região detectada (o OCR roda na imagem inteira, como na especificação).
- Escolha final das classes (pendente com o professor; a lista é configuração).
- Alarmes por objeto detectado (fase 10).
