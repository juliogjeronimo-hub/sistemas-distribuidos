# Requirements Document

## Introduction

Esta spec aceita a classe COCO `vase` como classe-alvo, além de `cup` e `potted plant`. A decisão vem de uma medição real: o vaso de concreto de `images\image2.jpg` (fixture `potted-plant-with-target.jpg`) é detectado pelo YOLOv8n como `vase` com confiança 0,85 e como `potted plant` com confiança 0,38, e as duas detecções são aceitas. Um vaso de planta pode ser classificado como `vase` ou como `potted plant`. A inclusão de `vase` se justifica por essa medição, com a ressalva de que vasos decorativos e floreiras podem gerar falso positivo (ver Requisito 4).

A spec 07a (`..\07a-motor-analise\requirements.md`, requisito 5) define a lista inicial como `cup` e `potted plant` e declara que outras classes do COCO, como `vase`, não entram naquela spec. Esta spec muda essa decisão. A 07a não é editada.

**Objetivo:** aceitar `vase` no filtro de classes do Motor, sem alterar o modelo, o limiar de confiança ou os contratos de eventos.

**Conceito de Sistemas Distribuídos:**
- **Configuração externa de componente:** o conjunto de classes aceitas muda pela chave `Vision:Classes`, sem recompilar o Worker.
- **Evidência reproduzível:** o critério de aceite é um smoke test na imagem Docker, com fixtures fixas e resultados registrados, e não uma avaliação visual.
- **Falsos positivos:** aceitar uma classe nova amplia o conjunto de detecções. A spec exige medir esse efeito nos casos sem alvo antes de dar a mudança como concluída.

## Glossary

- **Motor**: o motor de análise do Worker Vision (`Load → Decode → Detect → Ocr`), descrito na 07a.
- **Classe-alvo**: classe COCO listada em `Vision:Classes`.
- **Detecção aceita**: detecção de classe-alvo com confiança maior ou igual a `Vision:MinConfidence`.
- **Caso sem alvo**: imagem em que o Motor não produz nenhuma detecção aceita.

## Requirements

### Requirement 1: Aceitação da classe vase

**User Story:** As a responsável pelo Vision, I want a classe `vase` aceita como alvo, so that vasos detectados pelo modelo como `vase` entrem na análise junto com as demais classes-alvo.

#### Acceptance Criteria

1. WHEN o modelo detecta um objeto da classe COCO `vase` com confiança maior ou igual a `Vision:MinConfidence`, THE Motor SHALL aceitar a detecção como classe-alvo.

### Requirement 2: Lista de classes sincronizada

**User Story:** As a responsável pela configuração, I want a mesma lista de classes no `appsettings.json` e no padrão do código, so that o comportamento não dependa de qual fonte foi lida.

#### Acceptance Criteria

1. THE Worker SHALL usar `cup`, `potted plant` e `vase` em `Vision:Classes` no `appsettings.json`.
2. THE VisionOptions SHALL usar `cup`, `potted plant` e `vase` como valor padrão de `Classes`.

### Requirement 3: Preservação de múltiplas classes

**User Story:** As a viewer, I want todas as detecções aceitas de uma imagem preservadas, so that objetos de classes diferentes não se escondam uns dos outros.

#### Acceptance Criteria

1. WHEN a imagem contém detecções aceitas de duas ou mais classes-alvo, THE Motor SHALL manter as detecções aceitas de todas essas classes.
2. WHEN a imagem contém pelo menos uma detecção aceita, THE Motor SHALL executar o OCR uma única vez.

### Requirement 4: Ausência de falso positivo

**User Story:** As a responsável pela qualidade do resultado, I want imagens sem alvo sem detecção aceita, so that a mudança de classes não gere falsos positivos.

#### Acceptance Criteria

1. WHEN a imagem não contém objeto de classe-alvo, THE Motor SHALL retornar zero detecções aceitas.
2. WHEN a imagem não contém detecção aceita, THE Motor SHALL não executar o OCR.

### Requirement 5: Caneca com alvo tratada explicitamente

**User Story:** As a responsável pelo Vision, I want a caneca de `cup-with-target.jpg` classificada como `cup`, so that o resultado publicado para essa foto reflita a classe que o modelo reconheceu.

#### Acceptance Criteria

1. WHEN a imagem `cup-with-target.jpg` é analisada, THE Motor SHALL aceitar a detecção da caneca com o nome `cup`.
2. WHEN a imagem `cup-with-target.jpg` é analisada, THE Motor SHALL executar o OCR uma única vez.

### Requirement 6: Copo de vidro medido e registrado

**User Story:** As a responsável pelo Vision, I want o copo de vidro medido e registrado, so that a decisão sobre esse caso seja baseada em resultado real.

#### Acceptance Criteria

1. WHEN a imagem `glass-with-target.jpg` é analisada, THE Motor SHALL produzir o resultado registrado na tabela de casos do critério de aceite.
2. THE Worker SHALL usar a mesma lista de `Vision:Classes` para todas as imagens, sem ajuste por caso.

### Requirement 7: Nome COCO original preservado

**User Story:** As a viewer, I want o nome COCO original de cada detecção preservado, so that um resultado de `vase` não seja apresentado como `cup`.

#### Acceptance Criteria

1. THE Motor SHALL manter o nome COCO da classe em cada detecção aceita.

## Critérios de aceite

1. Um smoke test, executado com `docker build --target smoke`, analisa os quatro casos da tabela abaixo mais o caso de regressão `potted-plant-with-target.jpg`, e compara cada resultado com o valor esperado registrado na tabela.

| Fixture | Resultado esperado | Situação |
|---|---|---|
| `cup-with-target.jpg` (`images\image1.jpg`) | Detecção aceita de `cup` (confiança medida 0,65); OCR executado | medido (build sem cache) |
| `glass-with-target.jpg` (`images\images.jpg`) | Caso de medição: `cup` 0,73 aceita; `dining table` 0,49 descartada; OCR executado | medido (build sem cache); sem asserção |
| `plant-no-pot-no-target.jpg` (`images\image3.jpg`) | Zero detecções aceitas; OCR não executado | medido (build sem cache) |
| `dog-no-target.png` (`images\image4.png`) | Zero detecções aceitas; OCR não executado | medido (build sem cache) |
| `potted-plant-with-target.jpg` (`images\image2.jpg`), regressão | `vase` 0,85 e `potted plant` 0,38 aceitas; OCR executado | medido (build sem cache) |

2. Se uma nova medição de `glass-with-target.jpg` não gerar detecção aceita, a spec registra essa limitação de cobertura (recall) e não adiciona outras classes COCO para compensar. A medição atual (`cup` 0,73 aceita) não aciona esta condição.
3. Um teste unitário verifica que o valor padrão de `VisionOptions.Classes` contém exatamente `cup`, `potted plant` e `vase`.
4. `dotnet build` do Worker em Release passa com zero erros e zero avisos, com `TreatWarningsAsErrors` habilitado.
5. A tabela acima é atualizada neste arquivo quando o smoke test é executado, com a data e a versão do modelo `yolov8n`.

## Dependências (não bloqueiam este documento)

- **Pergunta 4.1** de `docs\perguntas-professor.md` (linha 61), sem resposta: a lista de objetos de interesse não foi confirmada pelo professor. Se a resposta trouxer uma lista diferente, os requisitos 1 e 2 mudam.
- **Data e versão da medição:** os valores da tabela vieram do build sem cache registrado na 07a. A data da medição e a versão do modelo `yolov8n` ainda não estão registradas no critério 5.
- **Origem das fotos:** `glass-with-target.jpg` corresponde a `images\images.jpg` (copo de vidro sobre deque de piscina), conforme a 07a. O arquivo de origem não está em `tests\fixtures\`.
- **Fixtures inválidos (removidos):** `tests\fixtures\label.jpg` e `tests\fixtures\plant-and-mug.jpg` tinham 9 bytes e não eram JPEG válidos; foram removidos. `plant-and-mug.jpg` já tinha saído do smoke, porque não há foto válida com planta e caneca.

## Fora de escopo

- Treinar ou ajustar o modelo YOLOv8n.
- Alterar `Vision:MinConfidence` ou criar limiar por classe.
- Alterar contratos de eventos RabbitMQ ou o formato de resultado publicado.
- Aceitar outras classes COCO além de `vase`, como `wine glass` ou `bottle`.
- Remover `cup` ou `potted plant` da lista.
- Editar a spec 07a.
