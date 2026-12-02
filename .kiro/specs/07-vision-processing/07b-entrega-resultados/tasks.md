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

- [-] **6. E2E com uma réplica e evidência de crash**
  - Subir o compose, validar readiness e enviar as fixtures reais. Foto com alvo termina `Completed` com OCR; foto sem alvo termina `Completed` sem OCR; arquivo corrompido termina `Failed` em `Decode`.
  - Matar o Vision no meio de uma análise, religar e verificar que há exatamente um resultado por imagem.
  - *Checagem:* logs e consulta ao banco registrados em `docs/experimentos/07-vision-processing.md`.

- [~] **7. Fechar a 07b**
  - Rodar `dotnet test` dos projetos do Vision e do Images, build Release, e atualizar o relatório com resultados reais.
  - Escala para duas réplicas e vazão com 1 e 2 réplicas ficam como evidência opcional, só se o item 6 estiver estável.
  - Commit sugerido: `feat(vision): entrega resultados com idempotencia e retry`.
