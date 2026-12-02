# Design: 09 — Correções pontuais de specs anteriores

## Overview

Esta spec corrige um defeito no produtor de `ImageUploadedV1`. O Images publica o evento via Outbox, mas o `CausationId` sai nulo. A correção preenche o campo na montagem da mensagem. Nenhuma outra camada muda, porque a propagação até o header AMQP já existe.

### Análise do estado atual

- `UploadImageHandler.BuildOutboxMessage` (`src/Images/AgroLens.Images.Application/UseCases/Images/UploadImageHandler.cs`) cria `MessageId = Guid.CreateVersion7()` e não define `CausationId`.
- `OutboxWriter` (`src/Images/AgroLens.Images.Infrastructure/Outbox/OutboxWriter.cs`) grava `CausationId` no JSON de `headers` de `outbox_messages`. Não altera o valor.
- `OutboxPublisher` (`src/Images/AgroLens.Images.Infrastructure/Outbox/OutboxPublisher.cs`) lê `headers.CausationId` e monta o `EventEnvelope`. Não altera o valor.
- `RabbitMqEnvelope.ToBasicProperties` (`src/building-blocks/AgroLens.BuildingBlocks.Messaging.RabbitMq/RabbitMqEnvelope.cs`) grava o header `CausationId`. Hoje grava valor nulo.
- O Vision já aceita `CausationId` nulo (`ImageUploadedMessageProcessor`). A 07b, requisito funcional 1, exige o campo preenchido, e esta correção cumpre essa exigência do lado do produtor.

Consequência: a correção fica restrita a uma linha de atribuição, mais a geração do `MessageId` em variável local.

### Decisão: regra de preenchimento do CausationId

A publicação de `ImageUploadedV1` nasce de uma requisição HTTP de upload, não de outra mensagem. Não há mensagem causadora. Foram avaliadas quatro opções:

| Opção | Descrição | Resultado |
|---|---|---|
| A | `CausationId` = `MessageId` da própria mensagem | **Escolhida** |
| B | `CausationId` = identificador da requisição HTTP (`X-Correlation-Id` ou `TraceId`) | Rejeitada: o valor não é um `MessageId`, e `CorrelationId` já carrega esse papel |
| C | Deixar nulo e tornar o campo opcional | Rejeitada: contradiz a 07b e impede distinguir eventos raiz de eventos derivados |
| D | Gerar um `Guid` separado para `CausationId` | Rejeitada: o identificador não aponta para nenhuma mensagem real |

Regra adotada:

- Em uma publicação raiz, sem mensagem de origem, `CausationId` recebe o próprio `MessageId`. Um evento raiz é identificado pela igualdade entre os dois campos.
- Em uma publicação causada pelo consumo de outra mensagem, `CausationId` recebe o `MessageId` da mensagem consumida. Essa parte não é implementada nesta spec, porque o Images ainda não publica em resposta a consumo.

## Architecture

```mermaid
sequenceDiagram
    participant C as Cliente
    participant H as UploadImageHandler
    participant O as outbox_messages
    participant P as OutboxPublisher
    participant R as RabbitMQ
    participant V as Vision

    C->>H: POST upload (HTTP)
    H->>H: messageId = Guid.CreateVersion7()
    H->>O: grava payload e headers (CausationId = messageId)
    H-->>C: 202 Accepted
    P->>O: lê pendentes
    P->>R: publica com MessageId = messageId, header CausationId = messageId
    R->>V: entrega ImageUploadedV1
```

## Components and Interfaces

| Componente | Mudança |
|---|---|
| `UploadImageHandler.BuildOutboxMessage` | Gera `messageId` uma vez. Atribui `MessageId = messageId` e `CausationId = messageId.ToString()`. |
| `OutboxWriter`, `OutboxPublisher` | Nenhuma. |
| `RabbitMqEnvelope` | Nenhuma. |
| `ImageUploadedV1` (contrato) | Nenhuma. |
| `AgroLens.Images.Application.UnitTests` (novo) | Projeto de teste unitário do handler. |

Identificador como texto: `Guid.ToString()` no formato minúsculo com hífens, o mesmo usado em `RabbitMqEnvelope.ToBasicProperties` para `MessageId`. O Vision já grava `CausationId` nessa forma em `AnalysisResultRecorder`.

## Data Models

Sem alteração de schema. O campo `CausationId` já existe no JSON `headers` de `outbox_messages`. Nenhuma migration é criada.

## Error Handling

- Falha em `unitOfWork.CommitAsync` continua removendo o arquivo órfão, como hoje. A correção não altera esse fluxo.
- Mensagens já gravadas em `outbox_messages` com `CausationId` nulo e estado pendente serão publicadas sem o campo. A spec não reescreve linhas existentes. Se o ambiente tiver pendências desse tipo no momento do deploy, elas devem ser publicadas antes, ou descartadas em ambiente de desenvolvimento. Esta decisão cabe ao responsável pelo deploy.
- A solução inteira ainda tem erros de compilação no Images, registrados como bloqueio conhecido na 07b. Por isso a verificação compila e testa projetos isolados, e não a solução.

## Testing Strategy

Testes unitários com fakes escritos à mão, sem pacotes novos:

- `UploadImageHandler`: upload válido gera exatamente um `OutboxMessage` com `Type = ImageUploadedV1`, `MessageId` não vazio e `CausationId` igual a `MessageId.ToString()`.
- Os fakes implementam `IImageStorage`, `IImageRepository`, `IOutboxWriter` e `IUnitOfWork`. `TimeProvider` usa um fake com instante fixo.

Propriedades de correção (PBT) não se aplicam a este ajuste, e por isso o documento não tem seção de Correctness Properties. A regra é uma atribuição determinística, e o único valor relevante de entrada é o `MessageId` gerado. Variar a entrada não encontraria defeitos adicionais.

Integração com broker (Testcontainers) não é exigida nesta spec. O header até o broker é coberto pela transformação já existente em `RabbitMqEnvelope`, e a verificação ponta a ponta fica no experimento E2E da 07b (requisito 2.3 de `requirements.md`).
