# Implementation Plan: 07c — Aceitar a classe `vase`

## Overview

A mudança é de configuração, testes e evidência. `DetectionPolicy`, `ImageAnalysisPipeline` e `CocoClassNames` não são alterados. As três fontes da lista de classes (`VisionOptions`, `appsettings.json` do Worker e `docker-compose.services.yml`) passam a conter `cup`, `potted plant` e `vase`. O smoke test passa a aceitar expectativas por caso e cobre os casos da tabela de aceite e a regressão de `potted-plant-with-target.jpg`.

**Conceito exercitado:** configuração externa de componente (`Vision:Classes`) e medição de falsos positivos por experimento reproduzível.

**Evidência:** smoke test `docker build --target smoke` e tabela atualizada em `requirements.md`.

Linguagem de implementação: C# (.NET 10), conforme o design.

## Tasks

- [x] 1. Sincronizar a lista de classes nas três fontes de configuração
  - [x] 1.1 Atualizar o default de `Classes` em `src/Vision/AgroLens.Vision.Application/VisionOptions.cs`
    - Valor padrão passa a `["potted plant", "cup", "vase"]`
    - _Requirements: 1.1, 2.2_

  - [x] 1.2 Atualizar `Vision:Classes` em `src/Vision/AgroLens.Vision.Worker/appsettings.json`
    - Lista `"potted plant"`, `"cup"`, `"vase"`
    - _Requirements: 2.1_

  - [x] 1.3 Adicionar `Vision__Classes__2: "vase"` ao serviço `vision-worker` em `deploy/docker-compose.services.yml`
    - Sem o índice `2`, a variável de ambiente sobrescreveria o `appsettings.json` e a mudança não valeria no container
    - _Requirements: 1.1, 2.1_

- [x] 2. Ajustar e acrescentar testes unitários de exemplo
  - [x] 2.1 Ajustar `Defaults_Pilot_MatchesSpecSettings` (`DefaultClasses`) em `VisionOptionsTests`
    - Comparar como conjunto, sem depender de ordem, com `cup`, `potted plant` e `vase`
    - Projeto `AgroLens.Vision.Application.UnitTests`
    - _Requirements: 2.2_

  - [ ]* 2.2 Escrever testes de sincronização das fontes de configuração
    - `WorkerAppSettings_Classes_MatchVisionOptionsDefault`: lê o `appsettings.json` do Worker e compara com `new VisionOptions().Classes`
    - `ComposeServices_VisionClasses_MatchVisionOptionsDefault`: lê `Vision__Classes__N` do `docker-compose.services.yml` e compara
    - Projeto `AgroLens.Vision.Application.UnitTests`
    - _Requirements: 2.1, 2.2_

  - [ ]* 2.3 Escrever testes de exemplo no Domain
    - `Accepts_VaseAtMinConfidence_ReturnsTrue` em `DetectionPolicyTests` (borda: confiança igual a `MinConfidence`)
    - `Complete_CupAndVase_KeepsBoth` em `AnalysisTests`
    - Os arrays fixos existentes dos testes não mudam, salvo dependência de `vase`
    - Projeto `AgroLens.Vision.Domain.UnitTests`
    - _Requirements: 1.1, 3.1_

- [x] 3. Testes de propriedade (FsCheck.Xunit)
  - [x] 3.1 Adicionar a dependência `FsCheck.Xunit` aos projetos `AgroLens.Vision.Domain.UnitTests` e `AgroLens.Vision.Application.UnitTests`
    - Seguir o gerenciamento de pacotes existente do repositório (versão central, se houver)
    - Geradores: nomes entre os 80 de `CocoClassNames` mais strings arbitrárias; confiança em [0, 1] incluindo exatamente `MinConfidence`; listas de 0 a 20 detecções com caixas válidas
    - _Requirements: 1.1, 3.1, 3.2, 4.1, 4.2_

  - [ ]* 3.2 Escrever teste de propriedade para `DetectionPolicy`
    - **Property 1: A política aceita exatamente classes-alvo com confiança suficiente**
    - `[Property(MaxTest = 100)]` com marcador `// Feature: 07c-classe-vase, Property 1`
    - Projeto `AgroLens.Vision.Domain.UnitTests`
    - **Validates: Requirements 1.1, 4.1**

  - [ ]* 3.3 Escrever teste de propriedade para preservação em `Analysis`
    - **Property 2: Classes-alvo aceitas são todas preservadas com o nome COCO original**
    - `[Property(MaxTest = 100)]` com marcador `// Feature: 07c-classe-vase, Property 2`
    - Projeto `AgroLens.Vision.Domain.UnitTests`
    - **Validates: Requirements 3.1, 7.1**

  - [ ]* 3.4 Escrever teste de propriedade para a regra de OCR do pipeline
    - **Property 3: OCR executa uma vez se houver detecção aceita e nunca caso contrário**
    - Usar `AnalysisHarness` e os fakes existentes; `[Property(MaxTest = 100)]` com marcador `// Feature: 07c-classe-vase, Property 3`
    - Projeto `AgroLens.Vision.Application.UnitTests`
    - **Validates: Requirements 3.2, 4.2**

- [ ] 4. Atualizar o smoke test em `tests/vision/AgroLens.Vision.Smoke`
  - [x] 4.1 Reescrever `SmokeCase.cs` com expectativas explícitas
    - Campos `RequiredAcceptedClasses`, `ForbiddenRawClasses` e `ExpectOcr`, conforme o design
    - _Requirements: 5.1, 5.2, 6.1_

  - [x] 4.2 Ajustar `SmokeRunner.cs` para as novas verificações
    - Verificar classes aceitas obrigatórias e classes brutas proibidas usando `observations.Detections`
    - Verificar `OcrCalls == 1` quando há detecção aceita e `0` quando não há
    - Para casos de medição (`ExpectOcr` nulo e sem obrigatórias), imprimir classe, confiança e se foi aceita, sem falhar pelo resultado
    - _Requirements: 3.2, 4.1, 4.2, 5.2, 6.1_

  - [-] 4.3 Atualizar `Program.cs`: caneca como `cup`, sem `vase`; transferida para a tarefa 6 da 07a
    - Transferida para a tarefa 6 da 07a (`..\07a-motor-analise\tasks.md`), que implementa o harness. Esta spec não a conclui.
    - `cup-with-target.jpg`: `cup` aceita, OCR executado
    - `glass-with-target.jpg`: caso de medição, sem asserção
    - `plant-no-pot-no-target.jpg` e `dog-no-target.png`: zero aceitas, sem OCR
    - `potted-plant-with-target.jpg`: caso de regressão, `vase` e `potted plant` aceitas, OCR executado
    - Usar uma única `DetectionPolicy` para todos os casos; `plant-and-mug.jpg` sai do harness
    - _Requirements: 4.1, 4.2, 5.1, 5.2, 6.1, 6.2_

- [x] 5. Atualizar a suposição da pergunta 4.1 em `docs/perguntas-professor.md` (linha 61)
  - Incluir `vase` na "Suposição atual" e mencionar a medição que motivou a inclusão
  - _Requirements: 1.1_

- [~] 6. Checkpoint - Ensure all tests pass
  - Ensure all tests pass, ask the user if questions arise.
  - Confirmar `dotnet build -c Release` do Worker com zero erros e zero avisos

## Notes

- Tasks marcadas com `*` são opcionais e podem ser puladas para um MVP mais rápido. A tarefa 2.1 não é opcional porque cobre o critério de aceite 3.
- Não há collection Postman a criar: a mudança não cria nem altera rotas HTTP, `/health/*`, `/metrics` nem `X-Correlation-Id`.
- A execução do smoke com `docker build --target smoke` e a atualização da tabela de resultados em `requirements.md` (data e versão `yolov8n`, critério de aceite 5) são passos manuais, fora desta lista. Os valores da tabela já foram medidos (build sem cache, registrado na 07a); falta a data e a versão do modelo. os fixtures inválidos `label.jpg` e `plant-and-mug.jpg` (9 bytes) foram removidos de `tests/fixtures/`.
- Pergunta 4.1 ao professor segue sem resposta; se a lista oficial divergir, os requisitos 1 e 2 e o design mudam.

## Task Dependency Graph

```json
{
  "waves": [
    { "id": 0, "tasks": ["1.1", "1.2", "1.3"] },
    { "id": 1, "tasks": ["2.1", "3.1", "4.1", "5"] },
    { "id": 2, "tasks": ["2.2", "2.3", "3.2", "3.3", "3.4", "4.2"] },
    { "id": 3, "tasks": ["4.3"] },
    { "id": 4, "tasks": ["6"] }
  ]
}
```
