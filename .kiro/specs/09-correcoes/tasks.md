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

- [ ] 3. Vision: validar OCR positivo ponta a ponta
  - Motivo: nenhuma foto com texto legível foi fornecida, então o E2E não gera linha em `image_ocr_results`. Depende de a usuária fornecer a foto.
  - Critério de aceite: a foto fornecida termina `Completed` e gera ao menos uma linha em `image_ocr_results`, com a consulta ao banco registrada em `docs/experimentos/07-vision-processing.md`.

- [ ] 4. Vision: validar arquivo corrompido ponta a ponta
  - Motivo: o caminho `Failed` em `Decode` já tem teste unitário (`ResultProjectionTests`, `Failed_WithPendingImage_...`) e teste na Vision. Falta somente a evidência com o compose.
  - Critério de aceite: `files/e2e/corrupt-decode.jpg` termina `Failed` com motivo `Decode`, registrado em `docs/experimentos/07-vision-processing.md` com consulta ao banco.

- [ ] 5. Vision: validar tolerância a crash no meio da análise
  - Motivo: os testes Testcontainers cobrem crash antes e depois do commit, mas não a derrubada real do container da Vision no compose (requisito 11 da 07b). A requisição `Aguardar Completed: crash` da pasta E2E também fica fora do aceite da 07b.
  - Critério de aceite: com a Vision derrubada no meio de uma análise e religada, cada imagem tem exatamente uma linha em `analyses` e um resultado efetivo, com logs e consulta ao banco registrados em `docs/experimentos/07-vision-processing.md`.

- [ ] 6. Experimento 07: remover valores não medidos
  - Motivo: `docs/experimentos/07-vision-processing.md` traz vazão, percentis, status "✓" e logs de exemplo que não foram medidos. Isso contraria a exigência de evidência reproduzível da 07b.
  - Critério de aceite: o documento não contém número sem medição; cada valor não medido foi removido ou marcado "não medido"; cada resultado indica sua origem (comando, log ou consulta).

- [ ] 7. Commit das alterações de 07b e 09
  - Motivo: as edições de spec desta rodada ainda não foram commitadas. O commit só deve ser feito após revisão da usuária.
  - Critério de aceite: um commit com a descrição `feat(vision): entrega resultados com idempotencia e retry`, cujo corpo diz que o E2E cobre somente caminhos felizes e que OCR, arquivo corrompido e crash estão na spec `09-correcoes`.

- [ ] 8. Vision: cobrir crash após o commit do resultado nos testes de transação
  - Motivo: o `FaultSwitch` de `tests\AgroLens.Vision.IntegrationTests\TestDoubles.cs` derruba o primeiro commit, que agora é o do `ImageProcessingStartedV1`. Por isso os testes de crash antes do commit deixaram de cobrir a queda depois da análise, no commit do resultado final (`ImageAnalyzedV1` e Inbox na mesma transação).
  - Ação: permitir ao `FaultSwitch` pular N commits antes de falhar, e voltar a cobrir a queda no commit do resultado final, com o número de chamadas ao motor esperado para essa queda.
  - Condição de aceite: teste de integração que simula a queda no commit do resultado e verifica que a análise e a Inbox não são gravadas parcialmente e que a próxima execução completa uma única vez; suíte da Vision verde.

- [ ] 9. Vision e Images: isolar falhas no OutboxPublisher
  - Motivo: o `OutboxPublisher` da Vision e o do Images param no primeiro erro, e a mensagem travada bloqueia as seguintes.
  - Ação: tratar cada mensagem isoladamente, gravar `last_error` e seguir para a próxima; recriar o canal quando ele for fechado.
  - Aceite: uma mensagem com falha permanente não impede a publicação das demais, com teste de integração que comprova.

- [ ] 10. Vision: garantir topologia do RabbitMQ na inicialização
  - Motivo: após recriar o compose, a fila `vision.image-uploaded.v1` e o binding de `images.image-uploaded.v1` não existiam no broker.
  - Ação: garantir a declaração da topologia na inicialização do consumer e documentar o comportamento quando a fila não existe.
  - Aceite: após reiniciar a Vision, a fila e o binding existem no broker e uma publicação do Images é consumida.

- [ ] 11. Vision: corrigir espera em BrokerDeliveryTests
  - Motivo: `Pipeline_DuplicatePublishedMessage_ProducesOneAnalysisAndOneEffectiveEventPerImage` falha porque a condição de espera conta todas as linhas pendentes de Outbox, incluindo `ImageProcessingStartedV1`.
  - Ação: a condição deve contar apenas o evento final, ou aguardar a publicação dos dois tipos.
  - Aceite: suíte da Vision inteira verde.

- [ ] 12. Images: estabilizar CorrelationIdMiddlewareTests
  - Motivo: os 3 testes de `CorrelationIdMiddlewareTests` falharam com `TimeoutException` de named pipe do Docker na última rodada.
  - Ação: reexecutar com o Docker estável; se persistir, isolar a dependência de Docker nesses testes ou aumentar a estabilidade da factory.
  - Aceite: suíte do Images inteira verde (23 de 23).

- [ ] 13. Images: reidratar detecções e OCR na listagem
  - Motivo: `GET /v1/images` não carrega detecções nem OCR, porque `ListByCapturedAtAsync` não reidrata os resultados como o GET de detalhe.
  - Ação: reidratar detecções e OCR na listagem.
  - Aceite: teste de integração que lista uma imagem com detecção e confere a detecção na resposta.

## Notes

- Os testes do item 1.2 são obrigatórios, porque são a evidência da correção. Nenhuma subtarefa deste spec é opcional.
- Tarefas de outros specs ficam fora deste documento.

## Task Dependency Graph

```json
{
  "waves": [
    { "id": 0, "tasks": ["1.1"] },
    { "id": 1, "tasks": ["1.2"] },
    { "id": 2, "tasks": ["2"] },
    { "id": 3, "tasks": ["3", "4", "5", "6"] },
    { "id": 4, "tasks": ["7"] },
    { "id": 5, "tasks": ["9", "10", "11", "12", "13"] }
  ]
}
```
