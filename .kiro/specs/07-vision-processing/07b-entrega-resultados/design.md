# Design: 07b — Entrega confiável e projeção dos resultados

## Topologia

- Exchange durável: `agrolens.events`, tipo `topic`.
- Entrada do Vision: `vision.image-uploaded.v1`.
- Saídas do Vision: `vision.image-processing-started.v1`, `vision.image-analyzed.v1` e `vision.image-analysis-failed.v1`.
- Consumidores do Images: uma fila por evento ou uma fila explicitamente documentada, todas duráveis e com `.dlq`.
- Mensagens persistentes, ack manual e publisher confirms.

A implementação deve usar as abstrações existentes de `IEventBus`, Inbox e Outbox. Não criar um segundo adapter RabbitMQ paralelo.

## Fluxo de sucesso

1. `ImageUploadedV1` chega ao consumidor.
2. O envelope é validado e o `MessageId` é usado como identidade da mensagem.
3. O Inbox é consultado antes de chamar o motor da spec 07a.
4. O motor retorna sucesso.
5. Uma transação grava `Analysis`, detecções, Inbox e `ImageAnalyzedV1` no Outbox.
6. O publisher do Outbox publica com envelope completo.
7. O consumidor confirma a mensagem somente depois da transação local.

O evento Started pode ser publicado antes do processamento como evento de progresso. Sua transação e sua relação com o Inbox devem ser documentadas; ele não substitui o commit final.

## Falhas e disposição

- Mensagem inválida: DLQ sem chamar o motor.
- Arquivo ausente ou imagem inválida: grava falha permanente e ack após commit.
- Timeout ou falha transitória: republica com `x-retry-count` e ack da entrega atual.
- Quarta execução com falha transitória (uma inicial e três retries): grava `ImageAnalysisFailedV1`, publica na DLQ e não reprocessa.
- Falha de infraestrutura (banco ou broker) na quarta execução: publica na DLQ sem `ImageAnalysisFailedV1`, e a imagem permanece `Pending`. Comportamento aceito, com alerta: log `Error` com `CorrelationId` e `MessageId`, sem dados pessoais.
- Crash antes do commit: a entrega permanece não confirmada e volta à fila.
- Crash após commit antes do ack: Inbox reconhece a entrega repetida e o consumidor confirma sem executar novamente.

Decisão: o limite são 4 execuções, ou seja, uma execução inicial e três retries. `x-retry-count` ausente ou `0` marca a execução inicial, e os retries publicados carregam `1`, `2` e `3`. Os atrasos são 1, 5 e 25 segundos. A falha na execução com `x-retry-count` = `3` vai para a DLQ.

## Persistência

Vision:

- `analyses` com índice único em `image_id`.
- `detections` com `id` próprio ou chave que permita duas ocorrências da mesma classe.
- `inbox_messages` com chave única `(message_id, consumer)`.
- `outbox_messages` com estado de publicação e locking `FOR UPDATE SKIP LOCKED`.

Images:

- `image_detections` com identificador próprio da ocorrência.
- `image_ocr_results` com uma projeção por imagem.
- `inbox_messages` com `(message_id, consumer)`.
- Transições finais não regridem o aggregate `Image`.

## Contrato entre consumer e adapter

Antes de implementar, verificar a API concreta de `RabbitMqConsumer`. O consumidor de resultados do Images deve sobrescrever o método real da abstração, usar o envelope real e nunca gerar `Guid.NewGuid()` para substituir `MessageId` ausente. Mensagem sem identidade deve ser inválida e ir para DLQ.

## Testes

- Unitários de política de disposição e transições do Images.
- Integração com PostgreSQL e RabbitMQ reais via Testcontainers.
- Teste de redelivery com mesmo `MessageId`.
- Teste de dois `MessageId` para o mesmo `ImageId`.
- Teste de duas detecções da mesma classe.
- Teste de crash antes do commit e depois do commit.
- Teste de arquitetura para dependências entre camadas.
- Smoke E2E com uma réplica antes de escalar.

## Bloqueios conhecidos

- A compilação da solução ainda tem erros no Images registrados na tarefa 5 da spec original.
- A integração `VisionResultConsumer` precisa ser alinhada à API concreta do adapter RabbitMQ.
- A chave atual `(image_id, class_name)` não suporta duas ocorrências da mesma classe.
- O relatório de throughput existente não deve ser considerado evidência até ser reproduzido com logs brutos.
