# Design: 07c — Aceitar a classe `vase`

## Overview

A mudança acrescenta `vase` ao conjunto de classes-alvo do Motor do Vision. Nenhuma lógica nova é necessária: `DetectionPolicy` já decide a aceitação por pertinência a um conjunto configurado (`Vision:Classes`) e por `MinConfidence`, e `ImageAnalysisPipeline` já executa o OCR somente quando alguma detecção é aceita. O trabalho é de configuração, testes e evidência (smoke test com medição real).

**Conceito de Sistemas Distribuídos exercitado:** configuração externa de componente (`Vision:Classes` muda o comportamento sem recompilar) e tolerância a falsos positivos medida por experimento reproduzível.

**Evidência produzida:** smoke test `docker build --target smoke` com as fixtures da tabela de aceite e a regressão de `potted-plant-with-target.jpg`, com a tabela de resultados atualizada em `requirements.md` (data e versão `yolov8n`).

### Decisões e justificativas

| Decisão | Justificativa |
|---|---|
| Não alterar `DetectionPolicy`, `ImageAnalysisPipeline` nem `CocoClassNames` | A política já é orientada por dados. `vase` já existe na tabela COCO (índice 75). Código novo só traria risco. |
| Manter o nome COCO (`vase`) sem mapear para `cup` | Requisito 7. Um mapeamento esconderia o erro de classificação do modelo e mudaria o significado do resultado publicado. |
| Lista única, sem limiar por classe | Requisito 6.2 e "Fora de escopo". |
| Corrigir também `docker-compose.services.yml` | O compose define `Vision__Classes__0/1`, que sobrescrevem o `appsettings.json` no container. Sem o índice `2`, a mudança não valeria no ambiente Docker. Esse arquivo não está nos requisitos 2.1 e 2.2; ver "Lacuna nos requisitos". |
| Smoke com expectativas por caso em vez de uma única classe esperada | `SmokeCase` com um só `ExpectedClass` não representa casos sem detecção aceita nem casos com mais de uma classe aceita esperada, como a regressão `potted-plant-with-target.jpg`. |

## Architecture

O fluxo do Motor (`Load → Decode → Detect → Ocr`) não muda. O efeito da mudança está só na entrada de configuração da política.

```mermaid
flowchart LR
    A[appsettings.json / env Vision__Classes__N] --> B[VisionOptions.Classes]
    D[Default de VisionOptions] -.fallback.-> B
    B --> C[DetectionPolicy.Create]
    C --> E[ImageAnalysisPipeline]
    E -->|alguma detecção aceita| F[OCR uma vez]
    E -->|nenhuma aceita| G[sem OCR]
```

Três fontes devem conter o mesmo conjunto, porque a configuração do .NET sobrescreve na ordem padrão ou cai no default:

1. `VisionOptions.Classes` (default no código).
2. `src/Vision/AgroLens.Vision.Worker/appsettings.json`.
3. `deploy/docker-compose.services.yml` (variáveis de ambiente do serviço `vision-worker`).

## Components and Interfaces

### Arquivos alterados

| Arquivo | Alteração |
|---|---|
| `src/Vision/AgroLens.Vision.Application/VisionOptions.cs` | Default de `Classes` passa a `["potted plant", "cup", "vase"]`. |
| `src/Vision/AgroLens.Vision.Worker/appsettings.json` | `"Classes": [ "potted plant", "cup", "vase" ]`. |
| `deploy/docker-compose.services.yml` | Adicionar `Vision__Classes__2: "vase"`. |
| `tests/vision/AgroLens.Vision.Smoke/SmokeCase.cs`, `Program.cs`, `SmokeRunner.cs` | Casos e verificação conforme abaixo. A atualização de `Program.cs` é feita pela tarefa 6 da 07a. |
| `tests/vision/**` (unitários) | Atualizar listas fixas e acrescentar testes. |
| `docs/perguntas-professor.md` (linha 61, "Suposição atual") | Atualizar a suposição da pergunta 4.1 para incluir `vase`. |

Não são alterados: `DetectionPolicy`, `ImageAnalysisPipeline`, `CocoClassNames`, contratos de eventos, `MinConfidence`, o `Dockerfile` (o estágio `smoke` já copia `tests/fixtures/`) e a spec 07a.

### Smoke test

`Program.cs` constrói `VisionOptions` com `new VisionOptions()`, portanto o smoke lê o **default do código**, não o `appsettings.json`. Isso é aceitável porque os dois são mantidos iguais e verificados por teste (ver Testing Strategy). O smoke usa uma única `DetectionPolicy` para todos os casos (requisito 6.2).

`SmokeCase` descreve expectativas explícitas:

```csharp
internal sealed record SmokeCase(
    string Name,
    string FileName,
    IReadOnlyList<string> RequiredAcceptedClasses,
    IReadOnlyList<string> ForbiddenRawClasses,
    bool? ExpectOcr);
```

Casos da tabela de aceite (`requirements.md`, critério 1) e o caso de regressão:

| Caso | Aceitas obrigatórias | Proibidas (brutas) | OCR |
|---|---|---|---|
| `cup-with-target.jpg` | `cup` | nenhuma | executado |
| `glass-with-target.jpg` | nenhuma (apenas registrada: `cup` 0,73 aceita, `dining table` 0,49 descartada) | nenhuma | executado, sem asserção |
| `plant-no-pot-no-target.jpg` | nenhuma; zero aceitas | nenhuma | não executado |
| `dog-no-target.png` | nenhuma; zero aceitas | nenhuma | não executado |
| `potted-plant-with-target.jpg` (regressão) | `vase` e `potted plant` | nenhuma | executado |

`glass-with-target.jpg` é um caso de **medição**: o runner imprime classe, confiança e se foi aceita, e não falha pelo resultado (requisito 6.1 e critério 2). Quando `ExpectOcr` é nulo e não há classes obrigatórias, o caso é de medição.

Os casos atuais de `Program.cs` são substituídos pelos da tabela acima. Essa troca é feita pela tarefa 6 da 07a.

`SmokeRunner` verifica `OcrCalls == 1` quando há detecção aceita e `0` quando não há (já expõe `SmokeObservations.OcrCalls`). A verificação de classes proibidas usa `observations.Detections` (brutas, antes do filtro). Nenhum caso atual proíbe classes, então o campo `ForbiddenRawClasses` fica vazio.

### Lacuna nos requisitos

Os requisitos 2.1 e 2.2 citam só `appsettings.json` e o default do código. O compose também define a lista e prevalece no container. Este design inclui o compose por necessidade funcional. Se preferir manter os requisitos estritos, a alternativa é remover as variáveis `Vision__Classes__*` do compose e deixar o `appsettings.json` valer; isso muda o comportamento de configuração do deploy e não foi adotado.

## Data Models

Sem mudança de modelo de dados, migração, evento ou contrato. `ImageAnalyzedV1` e `Detection` carregam o nome da classe como string e passam a poder conter `vase`. Consumidores (Images, Monitoring) tratam o nome como texto livre; o teste existente em `tests/images` usa `cup` e `potted plant` apenas como exemplo e não precisa mudar.

## Correctness Properties

*A property is a characteristic or behavior that should hold true across all valid executions of a system-essentially, a formal statement about what the system should do. Properties serve as the bridge between human-readable specifications and machine-verifiable correctness guarantees.*

Reflexão: os critérios 1.1, 4.1 e 7.1 convergem em uma propriedade sobre a política (aceita se e somente se classe-alvo e confiança suficiente) e em outra sobre preservação do nome. Os critérios 3.2 e 4.2 são os dois lados da mesma regra de OCR e foram unidos. Os critérios 2.x, 5.x e 6.x não são propriedades (configuração fixa ou dependência do modelo real) e ficam em exemplos e no smoke.

### Property 1: A política aceita exatamente classes-alvo com confiança suficiente

*For any* detecção com nome de classe e confiança em [0, 1], `DetectionPolicy` criada com `{cup, potted plant, vase}` e `MinConfidence` m aceita a detecção se e somente se o nome está nesse conjunto e a confiança é maior ou igual a m. Em particular, uma lista de detecções sem nenhuma classe-alvo produz zero detecções aceitas.

**Validates: Requirements 1.1, 4.1**

### Property 2: Classes-alvo aceitas são todas preservadas com o nome COCO original

*For any* lista de detecções válidas, o resultado da `Analysis` concluída contém todas as detecções aceitas da lista (de qualquer classe-alvo, sem perda entre classes) e cada uma mantém o `ClassName` recebido do detector, sem mapeamento (`vase` permanece `vase`).

**Validates: Requirements 3.1, 7.1**

### Property 3: OCR executa uma vez se houver detecção aceita e nunca caso contrário

*For any* lista de detecções devolvida pelo detector, o `ImageAnalysisPipeline` chama o reconhecedor de texto exatamente uma vez se a lista contém ao menos uma detecção aceita pela política, e zero vezes se não contém.

**Validates: Requirements 3.2, 4.2**

## Error Handling

Nenhum caminho de erro novo. As falhas por estágio (`Load`, `Decode`, `Detect`, `Ocr`) seguem a tabela da spec 07a.

- Lista de classes inválida (vazia ou com nome em branco) continua falhando em `VisionOptions.Validate()` com `Validation.Classes`.
- Nome de classe escrito errado em `Vision:Classes` (por exemplo `vases`) é válido para a política e nunca casa com o modelo. É o risco de configuração desta mudança e é coberto pelos testes de sincronização das três fontes.
- Falso positivo: `vase` pode casar com objetos que não são alvo, e vasos decorativos ou floreiras podem gerar `vase` aceita. A mitigação é medir os casos sem alvo (`plant-no-pot-no-target.jpg`, `dog-no-target.png`) no smoke. A medição atual dá zero detecções aceitas nos dois. Se algum deles produzir `vase` aceita em uma nova medição, a mudança não é concluída e o achado volta para `requirements.md`.
- Recall: se `glass-with-target.jpg` não gerar detecção aceita em uma nova medição, registra-se a limitação sem adicionar classes (critério de aceite 2). A medição atual (`cup` 0,73 aceita) não aciona essa condição.

## Testing Strategy

PBT se aplica à parte pura (política e regra de OCR do pipeline com fakes), e as propriedades acima usam esse caminho. Configuração e modelo real não são propriedades e usam exemplos e smoke.

### Biblioteca e configuração de PBT

- **FsCheck.Xunit** (integração com xUnit), adicionada aos projetos de teste `AgroLens.Vision.Domain.UnitTests` e `AgroLens.Vision.Application.UnitTests`. Nenhuma das bibliotecas de PBT está no repositório hoje. Não se implementa gerador próprio.
- Cada propriedade é um único teste com `[Property(MaxTest = 100)]` no mínimo.
- Cada teste traz o marcador: `// Feature: 07c-classe-vase, Property N: <texto>`. Este é um comentário de rastreabilidade exigido pelo fluxo da spec.
- Geradores: nomes de classe sorteados entre os 80 nomes de `CocoClassNames` mais strings arbitrárias; confiança em [0, 1] incluindo o valor exatamente igual a `MinConfidence`; listas de 0 a 20 detecções com caixas válidas.
- Sem relógio real nem I/O. O pipeline usa os fakes já existentes em `tests/vision/AgroLens.Vision.Application.UnitTests` (`AnalysisHarness`).

### Testes unitários (exemplos)

Nomes seguem `Method_Scenario_ExpectedResult`.

| Teste | Projeto | Verifica | Req. |
|---|---|---|---|
| `Defaults_Pilot_MatchesSpecSettings` (ajustar `DefaultClasses`) | Application.UnitTests (`VisionOptionsTests`) | Conjunto padrão igual a `cup`, `potted plant`, `vase` (comparação como conjunto, sem depender de ordem) | 2.2 |
| `WorkerAppSettings_Classes_MatchVisionOptionsDefault` | Application.UnitTests | Lê `appsettings.json` do Worker e compara com `new VisionOptions().Classes` | 2.1 |
| `ComposeServices_VisionClasses_MatchVisionOptionsDefault` | Application.UnitTests | Lê `Vision__Classes__N` do `docker-compose.services.yml` e compara | 2.1 (compose) |
| `Accepts_VaseAtMinConfidence_ReturnsTrue` | Domain.UnitTests (`DetectionPolicyTests`) | Borda: `vase` com confiança igual a `MinConfidence` | 1.1 |
| `Complete_CupAndVase_KeepsBoth` | Domain.UnitTests (`AnalysisTests`) | Exemplo concreto de duas classes | 3.1 |

Os arrays fixos `["potted plant", "cup"]` em `DetectionPolicyTests`, `AnalysisTests`, `ImageAnalysisPipelineTests`, `AnalysisHarness` e `YoloPostProcessorTests` modelam a política de cada teste e não precisam mudar. Os que representam a configuração de produção devem receber `vase` apenas se o teste depender dela.

### Teste de arquitetura

Sem projetos nem referências novas. Os testes NetArchTest existentes do Vision permanecem como estão.

### Smoke test (integração)

- Executado com `docker build --target smoke` sobre `deploy/vision/models/yolov8n.onnx` e as fixtures de `tests/fixtures/`.
- Cobre os requisitos 5.1, 5.2, 6.1, 6.2 e os casos 4.1/4.2/3.2 em imagens reais.
- Após a execução: atualizar a tabela de `requirements.md` com os valores medidos, data e `yolov8n`, e registrar a saída do log (classes brutas e aceitas, confiança, chamadas de OCR).
- O smoke não é executado no CI padrão; precisa de Docker e do modelo.

### Critérios de aceite × verificação

| Critério (requirements.md) | Verificação |
|---|---|
| 1 (smoke com os casos da tabela e a regressão) | Smoke target Docker |
| 2 (limitação de recall) | Registro textual se uma nova medição de `glass-with-target.jpg` não tiver detecção aceita |
| 3 (default `VisionOptions.Classes`) | `Defaults_Pilot_MatchesSpecSettings` |
| 4 (`dotnet build` Release, zero avisos) | `dotnet build -c Release` do Worker |
| 5 (tabela atualizada) | Passo manual após o smoke |

### Coleção Postman

A mudança não cria nem altera rotas HTTP, `/health/*`, `/metrics` ou `X-Correlation-Id`. Não há collection a criar ou atualizar.

### Dependências abertas

- Pergunta 4.1 de `docs/perguntas-professor.md` sem resposta do professor. Se a lista oficial divergir, os requisitos 1 e 2 e este design mudam.
- Medição registrada sem data e sem versão do modelo no critério 5 de `requirements.md`.
- Fixtures `label.jpg` e `plant-and-mug.jpg` (9 bytes, inválidos) foram removidos de `tests/fixtures/`. Nenhum é caso desta spec.
