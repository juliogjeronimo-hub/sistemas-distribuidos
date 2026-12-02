# Requirements Document

## Introduction

Esta spec reúne correções pontuais de specs já entregues. Não adiciona funcionalidade de negócio. A primeira correção trata do campo `CausationId` do envelope de `ImageUploadedV1`, publicado pelo Images. Hoje o campo sai sempre nulo, e o Vision o trata como opcional por causa disso. O requisito 1 da spec 07b exige o campo preenchido, e esta spec faz o produtor cumprir essa exigência.

## Conceito de Sistemas Distribuídos

- **Troca de mensagens assíncrona e comunicação indireta:** o Images não chama o Vision. Ele publica um evento, e a cadeia de causalidade entre os serviços só pode ser reconstruída se cada mensagem registrar a mensagem que a causou.
- **Rastreabilidade:** `MessageId` identifica cada mensagem, e `CausationId` aponta para a mensagem causadora.

## Evidência produzida

- Teste unitário em `tests/images/AgroLens.Images.Application.UnitTests` que falha se o `CausationId` de `ImageUploadedV1` for nulo ou diferente do `MessageId`.
- Comando de verificação reproduzível descrito na tarefa 2 de `tasks.md`: compilação do Images.Infrastructure e execução do teste unitário.

## Glossary

- **Images**: serviço que recebe o upload de fotos, grava o arquivo e publica `ImageUploadedV1`.
- **Vision**: serviço consumidor de `ImageUploadedV1`.
- **ImageUploadedV1**: evento de integração publicado pelo Images após o upload.
- **MessageId**: identificador `Guid` único de cada mensagem, gerado na origem da publicação.
- **CausationId**: `MessageId` da mensagem que causou a publicação. Em uma publicação raiz, sem mensagem de origem, aponta para o próprio `MessageId`.
- **Outbox**: tabela `outbox_messages` do Images, gravada na mesma transação do agregado e publicada depois pelo `OutboxPublisher`.
- **Envelope**: metadados (`MessageId`, `OccurredAt`, `CorrelationId`, `CausationId`, `Type`, `Version`, `Producer`) enviados como propriedades AMQP junto do payload.

## Requirements

### Requirement 1: Images preenche CausationId em ImageUploadedV1

**User Story:** Como Vision, quero receber `CausationId` preenchido em `ImageUploadedV1`, para rastrear a mensagem de origem de cada análise.

#### Acceptance Criteria

1. WHEN `UploadImageHandler` monta a mensagem `ImageUploadedV1`, THE Images SHALL atribuir ao `CausationId` o mesmo valor do `MessageId` da própria mensagem.
2. THE Images SHALL gerar o `MessageId` de cada `ImageUploadedV1` uma única vez e reutilizar esse valor em `MessageId` e `CausationId`.
3. WHEN o `OutboxPublisher` publica `ImageUploadedV1`, THE Images SHALL enviar o `CausationId` no header AMQP `CausationId`, com o mesmo valor do `MessageId`.
4. THE Images SHALL manter inalterado o payload de `ImageUploadedV1`, sem campos adicionados ou removidos.

### Requirement 2: Evidência automatizada da correção

**User Story:** Como professor avaliador, quero um teste e um comando reproduzível que comprovem a correção, para verificar o resultado sem depender de execução manual.

#### Acceptance Criteria

1. THE Images.Application.UnitTests SHALL conter um teste que comprova que o `OutboxMessage` de `ImageUploadedV1` tem `CausationId` igual à representação em texto do `MessageId`.
2. WHEN o comando de verificação da tarefa 2 é executado, THE projeto Images.Infrastructure SHALL compilar sem erros.
3. WHERE o Docker estiver disponível e o experimento E2E da spec 07b for executado, THE Images SHALL publicar `ImageUploadedV1` com o header `CausationId` preenchido, e o registro desse header SHALL ser anexado ao experimento da 07b.

### Requirement 3: Escopo limitado da correção

**User Story:** Como mantenedor do Vision, quero que a correção do Images não altere o comportamento do consumidor, para que a mudança de produtor possa ser verificada isoladamente.

#### Acceptance Criteria

1. THE spec 09 SHALL alterar somente a montagem da mensagem de Outbox de `ImageUploadedV1` no Images e os projetos de teste associados.
2. THE Vision SHALL manter, nesta spec, o tratamento atual de `CausationId` como campo opcional.

## Fora de escopo

- Tornar `CausationId` obrigatório no consumidor do Vision. Isso fica para um spec futuro.
- Propagar `CausationId` em publicações causadas por consumo de mensagens. O Images ainda não publica nenhuma mensagem em resposta a outra.
- Alterar contratos, payloads, migrations ou a implementação do adapter RabbitMQ.
- Atualizar versões de pacotes NuGet.
