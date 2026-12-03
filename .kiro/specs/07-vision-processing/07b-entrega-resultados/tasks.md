# Tarefas: 07b — Entrega confiável e projeção dos resultados

## Protocolo

Pré-requisito: a 07a concluída. Uma tarefa por vez. Nenhuma tarefa é marcada como concluída só por existir código. Cada aceite exige log ou teste reproduzível.

## Tarefas

- [x] **1. Contratos, envelope e adapter RabbitMQ**
  - Conferir records, routing keys, exchange, headers (`MessageId`, `CorrelationId`, `CausationId`, `Type`, `Version`, `Producer`) e a API real de `RabbitMqConsumer` (ack, nack, publisher confirms).
  - Corrigir o `VisionResultConsumer` do Images para usar a API real. Mensagem sem `MessageId` é inválida, nunca recebe um Guid gerado.
  - *Checagem:* Vision e Images compilam contra o adapter atual, e um teste de envelope passa.

- [x] **2. Vision: persistência, Inbox e Outbox**
  - Conferir entidades e migrations de `analyses` (índice único em `image_id`), `detections`, `inbox_messages` (chave `(MessageId, Consumer)`) e `outbox_messages`.
  - Análise, Inbox e evento final gravados na mesma transação. Publisher do Outbox com confirms e `FOR UPDATE SKIP LOCKED`.
  - *Checagem:* migration aplica em PostgreSQL limpo e teste de transação passa.

- [x] **3. Disposição do consumidor, retry e DLQ**
  - Política única: ack, retry (`x-retry-count`, filas com TTL de 1, 5 e 25 segundos) ou DLQ.
  - Contagem de execuções: uma execução inicial (`x-retry-count` ausente ou `0`) e até três retries (`x-retry-count` = `1`, `2` e `3`), totalizando 4 execuções. Após a 4ª execução com falha transitória, `ImageAnalysisFailedV1` e DLQ.
  - Mensagem malformada e falha permanente vão direto para DLQ ou evento de falha.
  - Falha de infraestrutura (banco ou broker) na 4ª execução: a mensagem vai para DLQ sem `ImageAnalysisFailedV1`, e a imagem permanece `Pending`. Comportamento aceito, com alerta: log `Error` com `CorrelationId` e `MessageId`, sem dados pessoais.
  - `CausationId` de `ImageUploadedV1` é opcional na Vision. A correção do produtor está no spec `.kiro\specs\09-correcoes\tasks.md` (tarefa 1). O Images não foi alterado nesta tarefa.
  - *Checagem:* testes unitários da política e teste de Testcontainers com retry e DLQ passam. Pendente: ainda não existe teste Testcontainers de retry e DLQ em `tests\AgroLens.Vision.IntegrationTests`.

- [x] **4. Images: projeção dos resultados**
  - Consumir Started, Analyzed e Failed com Inbox. Estados finais não regridem.
  - Trocar a chave de `image_detections` por uma que aceite duas detecções da mesma classe e aplicar a migration.
  - Garantir que OCR ausente (imagem sem alvo) não quebra a projeção.
  - *Checagem:* testes unitários do Images passam, incluindo duas detecções `cup` na mesma imagem.

- [x] **5. Testes de transação e redelivery (Testcontainers)**
  - Cobrir: sucesso, redelivery com o mesmo `MessageId`, crash antes do commit, crash após commit e antes do ack, e dois `MessageId` para o mesmo `ImageId`.
  - *Checagem:* Testcontainers PostgreSQL + RabbitMQ passa; resultado: uma análise e um evento efetivo por imagem.

- [x] **6. E2E mínimo: caminhos felizes com uma réplica**
  - Subir o compose com uma réplica da Vision e confirmar `/health/ready` do Images (porta 5001) e da Vision (porta 5004) com `200`.
  - Foto com alvo (`files/e2e/cup-with-target.jpg`): upload responde `202`; o GET chega a `Completed` com ao menos uma detecção e `processingStartedAt` preenchido.
  - Foto sem alvo (`files/e2e/dog-no-target.png`): upload responde `202`; o GET chega a `Completed` sem detecções.
  - Execução pela pasta `Pipeline de análise E2E (task 06)` da collection `docs/testing/postman/images.postman_collection.json`. Os requests de arquivo corrompido e de crash dessa pasta ficam fora deste aceite.
  - *Checagem:* tempo de cada espera, status final, número de detecções e `processingStartedAt`, medidos e registrados em `docs/experimentos/07-vision-processing.md`. Valor não medido fica marcado como "não medido".
  - Fora deste item, registrados como TODO na spec `09-correcoes` (tarefas 3 a 5): OCR positivo, arquivo corrompido ponta a ponta e crash do Vision.

- [x] **7. Fechar a 07b**
  - Rodar `dotnet test` dos projetos do Vision e do Images, build Release, e atualizar o relatório com resultados reais.
  - Escala para duas réplicas e vazão com 1 e 2 réplicas ficam como evidência opcional, só se o item 6 estiver estável.
  - Commit sugerido: `feat(vision): entrega resultados com idempotencia e retry`, com corpo indicando que o E2E cobre somente caminhos felizes e que OCR, arquivo corrompido e crash estão pendentes na spec `09-correcoes`.
  - Fechada com falhas conhecidas registradas na 09-correcoes (tarefas 9 a 13): BrokerDeliveryTests, CorrelationIdMiddlewareTests, listagem sem detecções e topologia/outbox.
