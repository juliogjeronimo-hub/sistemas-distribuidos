# Design: 07a — Motor local de análise Vision

## Decisão

Separar o motor local da entrega distribuída. O motor é chamado por uma interface da Application e não conhece RabbitMQ, banco nem eventos de integração.

## Componentes

- `IImageFileReader`: abre o `StorageKey` como stream (volume `images-data` em dev, somente leitura no Vision).
- `IImageDecodeVerifier`: confirma que o stream é uma imagem válida (`SixLabors.ImageSharp` 3.1.12).
- `IObjectDetector`: executa YOLO (ONNX Runtime) e devolve detecções brutas e metadados do modelo.
- `ITextRecognizer`: executa OCR e devolve texto, idiomas e duração. Só é chamado quando há alvo.
- `DetectionPolicy`: filtra classes e confiança com a configuração `Vision:Classes` e `Vision:MinConfidence`.
- `StageRunner`: aplica timeout, mede duração e converte falhas dos adapters em `StageFailure`.
- `IImageAnalysisPipeline`: orquestra `Load → Decode → Detect → Ocr (se houver alvo)`.
- `AnalyzeImageHandler`: transforma o resultado do pipeline em `Analysis` e `AnalysisOutcome`, sem persistir nem publicar.

## Fluxo com OCR condicional

```
Load ──falha──> Failed(Load, permanente)
 │
Decode ──falha──> Failed(Decode, permanente)
 │
Detect ──falha──> Failed(Detect, transitória ou permanente conforme erro)
 │
filtro por Vision:Classes e MinConfidence
 │
 ├── sem alvo ──> Completed (sem OCR)
 └── com alvo ──> Ocr ──falha──> Failed(Ocr)
                    └──> Completed (com texto, pode ser vazio)
```

## Regras de falha

| Situação | Estágio | Permanente | Ação do chamador |
|---|---|---:|---|
| Arquivo ausente ou sem leitura | `Load` | Sim | Publicar falha sem retry |
| Formato inválido | `Decode` | Sim | Publicar falha sem retry |
| Timeout de estágio | estágio atual | Não | Solicitar retry |
| Processo Tesseract ausente | `Ocr` | Sim na readiness | Não iniciar o consumidor |
| Erro temporário de I/O ou adapter | estágio atual | Não | Solicitar retry |
| Cancelamento do Worker | estágio atual | Não | Permitir redelivery |

A tabela é representada por códigos de erro testáveis, não por comparação de texto de exceptions.

## Tesseract

`TesseractCliRecognizer` usa `ProcessStartInfo.ArgumentList`, `UseShellExecute = false`, stdout UTF-8 e timeout. O arquivo temporário é removido em `finally`. Caminho do executável e idiomas vêm de `TesseractOptions`. Nada é interpolado em string de shell.

## Modelo

`ModelVersion` vem da configuração, com fallback estável para o nome do modelo. O SHA-256 é verificado pelo script de download, não a cada imagem.

## Testes

- Fakes para cada porta da Application.
- Teste de ordem: com alvo, `Ocr` roda; sem alvo, não roda; após falha, nenhuma etapa seguinte roda.
- Teste do OCR com executável fake: saída normal, texto vazio, código de saída diferente de zero e timeout.
- Smoke test separado, dentro da imagem Docker, com modelo e Tesseract reais. Os testes unitários não dependem de Tesseract instalado no host.

## Decisões fechadas

- **Storage:** volume nomeado `images-data` em dev. Bind mount para a VPS fica na fase 09.
- **ImageSharp:** versão 3.1.12, sem chave de licença. Vulnerabilidades ficam fora do escopo por decisão do grupo.
- **Stack:** C#, ONNX Runtime, Tesseract por processo, conforme `roadmap.md` (D1).
- **Classes:** `cup` e `potted plant`, configuráveis.
