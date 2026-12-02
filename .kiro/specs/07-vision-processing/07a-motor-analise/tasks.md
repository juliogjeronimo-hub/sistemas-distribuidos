# Implementation Plan: 07a — Motor local de análise Vision

## Overview

Uma tarefa por vez. Cada tarefa deixa build ou teste reproduzível. Se uma dependência externa impedir a validação, registrar o bloqueio sem marcar a tarefa como concluída. Nenhuma tarefa é marcada como concluída só por existir código no repositório.

## Tasks

- [x] 1. Contratos, opções e falhas
  - Revisar `IImageFileReader`, `IImageDecodeVerifier`, `IObjectDetector`, `ITextRecognizer`, `PipelineResult`, `StageFailure` e `AnalysisOutcome`. Remover dependências de infraestrutura da Application.
  - Definir `VisionOptions` (inclui `Classes`, `MinConfidence`, `StageTimeoutSeconds`), `TesseractOptions` (inclui `Languages`) e a matriz permanente/transitória por código de erro.
  - *Checagem:* projetos Application e Domain compilam, e testes de opções e códigos de erro passam.

- [x] 2. Motor de imagem: StageRunner, Load e Decode
  - Corrigir o `StageRunner` e cobrir sucesso, timeout, cancelamento externo, `Result.Failure` e exceção de adapter.
  - Implementar ou corrigir o `IImageFileReader` (volume em dev) e o `IImageDecodeVerifier` (ImageSharp 3.1.12).
  - Testar arquivo ausente, stream vazio, acesso negado e imagem corrompida. Falhas de Load e Decode são permanentes e não chamam Detect nem Ocr.
  - *Checagem:* testes de Application e de Infrastructure de imagem passam.

- [x] 3. Detector YOLO e política de classes
  - Testar letterbox, conversão de coordenadas, NMS, confiança mínima e filtro por `Vision:Classes` (`cup` e `potted plant`).
  - Corrigir a origem de `ModelVersion` (configuração).
  - *Checagem:* testes com tensor sintético passam.

- [x] 4. Adapter Tesseract
  - Corrigir compilação e contrato de `TesseractCliRecognizer`.
  - Testar com executável fake: `ArgumentList`, stdout UTF-8, texto vazio, stderr, código de saída diferente de zero, executável ausente, timeout e remoção do arquivo temporário.
  - *Checagem:* testes unitários passam e nenhum argumento passa por shell.

- [x] 5. Pipeline, handler e DI do Worker
  - Garantir `Load → Decode → Detect → Ocr (só com alvo)`, stream reposicionado em cada etapa e interrupção após falha.
  - Testar: com alvo roda OCR; sem alvo não roda OCR; falha do OCR gera `Failed(Ocr)`; handler monta `Analysis` concluída ou falha, sem persistir nem publicar.
  - Registrar detector, OCR, opções e `TimeProvider` no Worker.
  - *Checagem:* `dotnet build src/Vision/AgroLens.Vision.Worker/AgroLens.Vision.Worker.csproj -c Release` passa sem erros, e os testes unitários do Application passam.

- [x] 6. Smoke test no ambiente Docker do motor
  - Confirmar modelo ONNX, Tesseract, idiomas `por` e `eng`, usuário não-root e imagem .NET 10.
  - Executar um smoke test real sem RabbitMQ, com fotos com alvo e sem alvo.
  - Harness: projeto de console `tests/vision/AgroLens.Vision.Smoke/` (namespace `AgroLens.Vision.Smoke`; pasta em minúsculas, como as demais de `tests/vision/`, porque o contexto Linux do Docker diferencia maiúsculas) que chama `ICommandHandler<AnalyzeImageCommand, AnalysisOutcome>` diretamente, sem RabbitMQ, EF Core nem ASP.NET. Roda dentro da imagem pelo stage `smoke` do `Dockerfile` do Worker.
  - Default do modelo: `Vision:Yolo:ModelPath` passa a `/app/models/yolov8n.onnx` em `InfrastructureServiceCollectionExtensions`, alinhado com o `Dockerfile` e o compose.
  - Classes-alvo: `cup`, `potted plant` e `vase`, em `Vision:Classes` (`src\Vision\AgroLens.Vision.Worker\appsettings.json`) e no default de `Classes` (`src\Vision\AgroLens.Vision.Application\VisionOptions.cs`). A decisão de manter `vase` é do usuário; a reversão para `cup` e `potted plant` não será feita.
  - Motivação: a classe `vase` fica na configuração desta tarefa por decisão do usuário. A medição do vaso de concreto (`images\image2.jpg`, fixture `potted-plant-with-target.jpg`) deu `vase` 0,85 e `potted plant` 0,38, ambos aceitos. Detalhes em `..\07c-classe-vase\requirements.md`.
  - Limitação conhecida: vaso decorativo ou floreira pode gerar falso positivo. O critério de falso positivo está na 07c.
  - Estado da 07c: as tarefas 1.1 (default de `VisionOptions`), 1.2 (`appsettings.json` do Worker) e 1.3 (`Vision__Classes__2: "vase"` no serviço `vision-worker` de `deploy/docker-compose.services.yml`) estão concluídas com `vase`. As tarefas 2.1, 3.1, 4.1, 4.2 e 5 também estão concluídas. A 4.3 (`Program.cs`) continua `[-]` e ainda espera `vase` em `cup-with-target`; esse caso é tratado nesta tarefa.
  - Testes que dependem do default: ajustar `VisionOptionsTests` (`Defaults_Pilot_MatchesSpecSettings`, que já espera `cup`, `potted plant` e `vase`) e o teste `Decode_CupVaseAndPottedPlant_...` em `YoloPostProcessorTests.cs`.
  - Dependência: pergunta 4.1 de `docs\perguntas-professor.md` (linha 61), ainda sem resposta. Registrada como dependência, não como bloqueio. Se a lista oficial mudar, `Vision:Classes`, o default e os testes acima mudam.
  - Log de checagem no início do smoke: `tesseract --version`, `tesseract --list-langs` (com `por` e `eng`), `id -u` (deve ser 1001) e `dotnet --list-runtimes`.
  - Casos do harness (expectativas por caso):
    - `cup-with-target.jpg`: `cup` aceita e OCR executado.
    - `potted-plant-with-target.jpg`: `potted plant` aceita e OCR executado.
    - `plant-no-pot-no-target.jpg` e `dog-no-target.png`: zero detecções aceitas e OCR não executado.
    - `glass-with-target.jpg`: caso de medição, registra classe, confiança e se foi aceita, sem asserção.
    - Remover o caso `plant-and-mug.jpg`: não há foto válida com planta e caneca.
  - Evidência atual (build sem cache): caneca (`cup-with-target`, `image1.jpg`) como `cup` 0,65; copo de vidro (`glass-with-target`) como `cup` 0,73; planta sem vaso (`plant-no-pot-no-target`) e cachorro (`dog-no-target`) sem detecção; vaso de concreto (`potted-plant-with-target`) como `vase` 0,85 e `potted plant` 0,38.
  - Build e execução: `docker build --no-cache ... --target smoke`, com o log da execução gravado em `%TEMP%`.
  - *Checagem:* `SMOKE RESULT: PASS` com os casos acima, e as checagens de ambiente passando: `tesseract --version`, `tesseract --list-langs` com `por` e `eng`, `id -u` = 1001, runtime .NET 10 e modelo ONNX presente.
  - *Estado:* a última execução, feita antes desta mudança, passou nas checagens de ambiente (Tesseract 5.3.4, idiomas `eng`, `osd` e `por`, uid 1001, .NET 10.0.13, modelo encontrado). As duas fotos inválidas de 9 bytes (`plant-and-mug.jpg` e `label.jpg`) falharam na etapa `Decode`; ambas foram removidas. A execução com os casos finais ainda não foi feita. A tarefa só fecha com `SMOKE RESULT: PASS`.

- [x] 7. Fechar a 07a
  - Registrar comandos, resultados reais e bloqueios restantes.
  - Commit sugerido: `feat(vision): estabiliza motor local de analise`. Não executado; ver os commits sugeridos abaixo.
  - *Comandos e resultados (`[data a informar pelo usuário]`):*
    - `docker build --no-cache -f src/Vision/AgroLens.Vision.Worker/Dockerfile --target smoke -t agrolens-vision:smoke .` → `DOCKER_BUILD_EXIT=0`.
    - Execução do stage `smoke` → `SMOKE_EXIT=0`, `SMOKE RESULT: PASS`.
    - Build do harness `tests\vision\AgroLens.Vision.Smoke` em Release → `BUILD_EXIT=0`.
    - Checagens de ambiente: Tesseract 5.3.4; `--list-langs` com `eng`, `osd` e `por`; uid 1001; .NET 10.0.13; modelo `/app/models/yolov8n.onnx` encontrado.
    - Casos:
      - `cup-with-target.jpg` (`image1.jpg`, caneca): `cup` 0,65 aceita; OCR executado; PASS.
      - `potted-plant-with-target.jpg` (`image2.jpg`, vaso de concreto): `vase` 0,85 e `potted plant` 0,38 aceitas; OCR executado; PASS.
      - `plant-no-pot-no-target.jpg` (`image3.jpg`, planta sem vaso): zero detecções; sem OCR; PASS.
      - `dog-no-target.png` (`image4.png`): zero detecções; sem OCR; PASS.
      - `glass-with-target.jpg` (`images.jpg`, copo de vidro): caso de medição, sem asserção. `cup` 0,73 aceita; `dining table` 0,49 descartada; OCR executado.
    - Fixtures `plant-and-mug.jpg` e `label.jpg` (9 bytes, inválidos) apagados do disco. Não estavam no git.
  - *Tarefa 6:* concluída. O smoke com build sem cache passou em `[data a informar pelo usuário]`, com `SMOKE RESULT: PASS`. O trecho "Estado" da tarefa 6 descreve a execução anterior e fica superado por este registro. Não foi editado, para manter o status das tarefas 1 a 6.
  - *Estado do repositório (`git status --short`, sem commit):* HEAD `6fa3d38 test(vision): troca foto sem alvo por planta sem vaso`. Pendente da 07a:
    - Motor: `src/Vision/**` (Application, Domain, Infrastructure, Worker), incluindo `VisionOptions.cs`, `AnalysisErrors.cs`, `Pipeline/`, `Decorators/`, `Dockerfile` e a migração `InitialVision`. Parte é modificada e parte é não rastreada.
    - Testes: `tests/vision/AgroLens.Vision.Smoke/` (modificado), `tests/vision/AgroLens.Vision.Application.UnitTests/`, `tests/vision/AgroLens.Vision.Infrastructure.UnitTests/`, `tests/vision/FakeTesseract/`, `tests/AgroLens.Vision.IntegrationTests/` e `tests/AgroLens.Vision.Architecture.Tests/` (não rastreados). `YoloPostProcessorTests.cs` foi removido.
    - Fixtures modificados: `tests/fixtures/cup-with-target.jpg` e `tests/fixtures/plant-no-pot-no-target.jpg`.
    - Classe `vase`: `src/Vision/AgroLens.Vision.Worker/appsettings.json`, `src/Vision/AgroLens.Vision.Application/VisionOptions.cs` (não rastreado) e `deploy/docker-compose.services.yml`.
    - Specs e docs: `.kiro/specs/07-vision-processing/07a-motor-analise/` e `07c-classe-vase/` (não rastreados), `.kiro/specs/07-vision-processing/tasks.md`, `tasks.meta.json` e `docs/perguntas-professor.md`.
    - Fora da 07a, não incluir nos commits desta etapa: logs e saídas soltos na raiz e em `.kiro/` (`*.log`, `*.txt`, `*.out`), a pasta `images/`, scripts `.bat` e `.ps1` da raiz e de `deploy/` (incluindo `deploy/commit-task7.bat` e `deploy/commit-task7-final.bat`, que não foram revisados nem executados), `migrate-vision.*` e os arquivos de Postman e de `deploy/` que não são da 07a.
  - *Commits sugeridos (não executados):*
    1. `feat(vision): estabiliza motor local de analise`: `src/Vision/**`, migração, `Dockerfile`, configuração com `vase` (`appsettings.json`, `VisionOptions.cs`, `deploy/docker-compose.services.yml`).
    2. `test(vision): adiciona harness de smoke test e fixtures do motor`: `tests/vision/**` e `tests/AgroLens.Vision.*`, mais `tests/fixtures/cup-with-target.jpg` e `plant-no-pot-no-target.jpg`.
    3. `docs(vision): registra decisão sobre a classe vase`: `07c-classe-vase/` e `docs/perguntas-professor.md`. Não contém código; a configuração fica no commit 1, conforme decisão do usuário.
    4. `docs(vision): registra fechamento da 07a`: `07a-motor-analise/` e `tasks.md` da spec pai.
  - *Pendências registradas (não resolvidas):*
    - Commit: os quatro commits acima, ainda não executados. Se `appsettings.json` ou `docker-compose.services.yml` tiverem mudanças fora da classe `vase`, separá-las com `git add -p`.
    - Formato de `tasks.md`: a divergência com a regra de idioma (`language-conventions`, que pede specs em português) não aparece como erro. `validate_spec_format` não encontrou problemas nesta execução. Títulos em inglês (`Implementation Plan`, `Overview`, `Tasks`, `Notes`) e ausência de negrito são a forma que o validador aceita. Decisão do usuário: manter ou traduzir os títulos.
    - Referências a `plant-and-mug.jpg` e `label.jpg` (não editadas):
      - `deploy\create-test-images.ps1`: linhas 52, 53, 55 e 56.
      - `deploy\generate-test-images.ps1`: linhas 37, 44, 47, 55, 75 e 76.
      - `deploy\create-test-images.csx`: linhas 14, 38, 41, 46 e 49.
      - `deploy\experiment-07-vision-processing.ps1`: o arquivo com esse nome não existe. As referências estão em `deploy\experiment-07-vision.ps1`, linhas 156 e 256.
      - `deploy\run-experiment-07.sh`: linha 12.
      - `deploy\test-experiment-07.ps1`: linha 11.
      - `docs\adr\0011-yolo-onnx-e-tesseract.md`: linha 54 (tarefa 8 do ADR).
      - `.kiro\specs\07-vision-processing\tasks.md` (tarefa 8 da spec pai): linha 75.
      - Os arquivos `deploy\create-test-images.ps1`, `deploy\create-test-images.csx`, `deploy\generate-test-images.ps1` e `deploy\run-test.ps1` aparecem como não rastreados no `git status`.
    - Data e versão da medição: os logs não têm data. A medição foi feita em `[data a informar pelo usuário]` com o modelo `yolov8n`. O script `deploy\vision\download-model.ps1` fixa o SHA-256 `65158DAD735BE799C2466FA15E260C09558080BD530B42A8D0C3D1B419AFD8B5`. Não conferi o arquivo nesta execução. A 07c, critério 5, também precisa desse dado.
    - Licença AGPL-3.0: o ADR 0011 já cita AGPL-3.0 nas linhas 40 e 59. Na linha 46, a origem do modelo é o GitHub da Ultralytics, mas o `download-model.ps1` baixa um espelho do Hugging Face (`inference4j/yolov8n`, linhas 8 e 10). Isso precisa ser corrigido no ADR.
    - Caso `glass-with-target`: sem asserção nesta spec. Decidir em spec futura se vira caso com expectativa.
    - Pergunta 4.1 de `docs\perguntas-professor.md` (linha 61): sem resposta. É dependência, não bloqueio.
## Notes

- A tarefa 6 depende da pergunta 4.1 de `docs\perguntas-professor.md` (linha 61), ainda sem resposta. Essa dependência não é bloqueio.
- A 4.3 da 07c continua `[-]` e foi transferida para a tarefa 6 desta spec.

## Task Dependency Graph

```json
{
  "waves": [
    { "id": 0, "tasks": ["1"] },
    { "id": 1, "tasks": ["2"] },
    { "id": 2, "tasks": ["3"] },
    { "id": 3, "tasks": ["4"] },
    { "id": 4, "tasks": ["5"] },
    { "id": 5, "tasks": ["6"] },
    { "id": 6, "tasks": ["7"] }
  ]
}
```
