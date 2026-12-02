# Implementation Plan: 09 — Correções pontuais de specs anteriores

## Overview

Uma tarefa por vez. Nenhuma tarefa é marcada como concluída só por existir código. Cada aceite exige teste ou comando reproduzível com resultado registrado. Não fazer commit nem push. Não atualizar versões de pacotes NuGet.

## Tasks

- [ ] 1. Images: preencher CausationId em ImageUploadedV1
  - [ ] 1.1 Preencher CausationId na montagem da mensagem de Outbox
    - Em `UploadImageHandler.BuildOutboxMessage`, gerar `messageId` uma única vez com `Guid.CreateVersion7()`.
    - Atribuir `MessageId = messageId` e `CausationId = messageId.ToString()`.
    - Não alterar `OutboxWriter`, `OutboxPublisher`, `RabbitMqEnvelope` nem o payload de `ImageUploadedV1`.
    - _Requisitos: 1.1, 1.2, 1.4, 3.1_

  - [ ] 1.2 Criar o projeto de teste unitário do Images.Application e escrever o teste de CausationId
    - Criar `tests/images/AgroLens.Images.Application.UnitTests/AgroLens.Images.Application.UnitTests.csproj` no padrão de `AgroLens.Images.Domain.UnitTests`, com referência a `src/Images/AgroLens.Images.Application`. Usar as mesmas versões de `xunit` (2.8.1) e `Microsoft.NET.Test.Sdk` (17.13.0) já usadas em `tests/vision`.
    - Adicionar o projeto à pasta `/tests/images/` de `AgroLens.slnx`.
    - Implementar fakes manuais de `IImageStorage`, `IImageRepository`, `IOutboxWriter` e `IUnitOfWork`, e um `TimeProvider` com instante fixo. Verificar a construção de `CapturedAtResolver` no código antes de instanciá-lo.
    - Teste: um upload JPEG válido gera um `OutboxMessage` com `Type = ImageUploadedV1` e `CausationId` igual a `MessageId.ToString()`.
    - Teste: o `MessageId` do `OutboxMessage` não é `Guid.Empty`.
    - _Requisitos: 1.1, 1.2, 2.1_

  - Critério de aceite da tarefa 1: os dois testes do item 1.2 passam, e a alteração toca apenas `UploadImageHandler.cs`, o novo projeto de teste e `AgroLens.slnx`.

- [ ] 2. Verificação
  - Executar `dotnet build src/Images/AgroLens.Images.Infrastructure/AgroLens.Images.Infrastructure.csproj` e confirmar zero erros. O projeto não tem teste unitário próprio, então a compilação é a verificação dele.
  - Executar `dotnet test tests/images/AgroLens.Images.Application.UnitTests/AgroLens.Images.Application.UnitTests.csproj` e confirmar que todos os testes passam.
  - Não usar `dotnet build AgroLens.slnx` como critério de aceite. A solução ainda tem erros de compilação no Images, bloqueio já registrado na 07b.
  - Não executar Testcontainers nesta tarefa. O experimento com broker real fica no E2E da 07b.
  - Registrar a saída dos dois comandos no relatório final da tarefa, com a data de execução.
  - _Requisitos: 2.1, 2.2_

## Notes

- Os testes do item 1.2 são obrigatórios, porque são a evidência da correção. Nenhuma subtarefa deste spec é opcional.
- Tarefas de outros specs ficam fora deste documento.

## Task Dependency Graph

```json
{
  "waves": [
    { "id": 0, "tasks": ["1.1"] },
    { "id": 1, "tasks": ["1.2"] },
    { "id": 2, "tasks": ["2"] }
  ]
}
```
