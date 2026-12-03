# Requisitos: 07b — Entrega confiável e projeção dos resultados

## Pré-requisito

A spec 07a deve estar concluída: o motor local precisa compilar e ter testes de sucesso, falha, timeout e OCR. A 07b não deve mascarar falhas do motor com mocks de integração.

## Objetivo

Integrar o motor ao RabbitMQ e ao PostgreSQL próprio do Vision e entregar os eventos ao Images, preservando idempotência, retry, DLQ e consistência eventual.

## Conceito de Sistemas Distribuídos

- **Troca de mensagens:** eventos via RabbitMQ e Outbox.
- **At-least-once:** ack manual, redelivery e Inbox.
- **Tolerância a falhas:** retry com backoff, DLQ e crash entre commit e ack.
- **Consistência eventual:** projeção dos resultados no Images.
- **Competing consumers:** múltiplas réplicas com `prefetch = 1`.
- **Evidência reproduzível:** Testcontainers, Compose e experimento de crash/reentrega.

## Requisitos funcionais

1. O consumidor deve aceitar somente envelopes válidos de `ImageUploadedV1`, com `MessageId`, `CorrelationId`, `CausationId`, tipo e versão.
2. O consumidor deve usar ack manual e `prefetch = 1`, confirmando somente após o commit local correspondente.
3. O Vision deve gravar análise, Inbox e evento final no Outbox na mesma transação.
4. Redelivery do mesmo `MessageId` não deve executar o motor novamente.
5. Novo `MessageId` para imagem que já possui análise deve obedecer à regra explícita de unicidade por `ImageId`, sem segunda análise.
6. Falhas permanentes devem gravar `ImageAnalysisFailedV1` e confirmar a mensagem sem retry.
7. Falhas transitórias devem ser executadas no máximo quatro vezes (uma execução inicial e três retries), com backoff de 1, 5 e 25 segundos. Depois disso, devem gerar evento de falha e DLQ. Falha de infraestrutura na quarta execução vai para DLQ sem evento de falha, com log `Error`.
8. As filas de evento e retry devem usar nomes, routing keys, headers e envelope conforme `messaging-rabbitmq.md`.
9. O Images deve consumir Started, Analyzed e Failed com Inbox, sem regredir `Completed` ou `Failed`.
10. O Images deve persistir múltiplas detecções da mesma classe em uma imagem.
11. O fluxo deve sobreviver a crash antes do commit e entre commit e ack sem duplicar análise ou evento efetivo.
12. Readiness deve verificar banco, broker e modelo; liveness deve verificar somente o processo.

## Critérios de aceite

- Testcontainers PostgreSQL + RabbitMQ passa para sucesso, duplicata, retry, DLQ e crash simulado.
- Build da solução passa sem erros e sem avisos tratados como erro.
- Uma imagem com duas ocorrências da mesma classe mantém as duas detecções.
- Compose com uma réplica conclui uma fixture real; somente depois o teste com duas réplicas é executado.
- 20 uploads com duas réplicas terminam sem análises duplicadas.
- O relatório de experimento contém logs e métricas reproduzíveis, não números estimados. A limpeza dos valores antigos e o crash real estão pendentes na spec `09-correcoes` (tarefas 5 e 6).

## Fora de escopo

- Alterar o algoritmo YOLO ou OCR.
- Precisão do modelo.
- Gateway ou novas rotas de negócio.
- Monitoring, Alerts e composição de Timeline.
