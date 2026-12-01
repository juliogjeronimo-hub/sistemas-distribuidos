# ADR 0011: YOLO v8 Nano com ONNX Runtime e Tesseract para análise de imagens

- **Status:** Aceito
- **Data:** 2025-01-10

## Contexto
O Vision é um worker em .NET que consome eventos `ImageUploadedV1`, analisa imagens e executa dois pipelines: detecção de objetos (YOLO) e reconhecimento de texto (Tesseract). O sistema é didático (disciplina de Sistemas Distribuídos) e os alunos implementarão a fase de Monitoramento (agregação de resultados). É crítico que a implementação seja simples, sem orquestração com Python, e que rode em um container com restrições de memória (1 GB) e CPU (1 núcleo).

**Conceito da disciplina exercitado:** processamento assíncrono e troca de mensagens; processamento de mídia em um microsserviço dedicado; tolerância a falhas; observabilidade de pipelines.

## Decisão
O Vision utilizará:

1. **Detector YOLO v8 Nano:** exportado para ONNX Runtime (`Microsoft.ML.OnnxRuntime`), com modelo pré-treinado COCO 80 classes. O arquivo `.onnx` não é versionado no repositório; um script PowerShell (`deploy/vision/download-model.ps1`) baixa o modelo, verifica o SHA-256 e o monta em `/models:ro` no container. Pré-processamento (letterbox, normalização) e pós-processamento (NMS, decodificação) implementados em C# com `SixLabors.ImageSharp` para conversão de coordenadas do espaço do modelo para o espaço da imagem original.

2. **OCR Tesseract:** invocado via `System.Diagnostics.Process` como cliente HTTP (linha de comando), com argumentos em lista (não em shell), timeout configurável, e saída via `stdout`. Os pacotes `tesseract-ocr`, `tesseract-ocr-por` e `tesseract-ocr-eng` estão incluídos na imagem Docker final.

**Implementação técnica:**
- Porta `IObjectDetector` em Application com adapter `OnnxYoloDetector` em Infrastructure.
- Porta `ITextRecognizer` em Application com adapter `TesseractCliRecognizer` em Infrastructure.
- Sessão ONNX única por processo (thread-safe); `IntraOpNumThreads` configurado de acordo com os CPUs do container.

## Alternativas consideradas
- **Python com YOLOv8 nativo + PyTesseract:** rejeita. Ofereceria performance marginalmente melhor, mas exigiria orquestração entre Python e C#, aumentaria o tamanho da imagem Docker, violaria a decisão D1 do roadmap e adicionaria complexidade operacional em ambiente didático.
- **TensorFlow.NET:** menos maduro que ONNX Runtime, maior overhead de inicialização, comunidade menor.
- **Wrapper NuGet do Tesseract (ex.: Tesseract.Net):** rejeita. Vincula-se a bibliotecas nativas específicas por SO e versão; Process + CLI é mais portável e permite atualizações de Tesseract sem recompilação.
- **YOLOv5 ou YOLOX:** modelos com licenças mais permissivas (YOLOv5 é AGPL3; YOLOX é Apache 2), mas YOLOv8 é amplamente documentado e suportado pela comunidade.

## Consequências
### Positivas
- Sem orquestração Python; todo o código e operação em C#.
- ONNX Runtime é amplamente testado, mantém compatibilidade com múltiplas plataformas (CPU, GPU, NPU) e é suportado pela Microsoft.
- Tesseract CLI é amplamente disponível (debian, alpine, macOS) e simples de invocar.
- Pré-processamento e pós-processamento em C# permitem logs estruturados e observabilidade fim-a-fim com `CorrelationId`.
- Adequado para fins educacionais (alunos aprendem integração de bibliotecas e tratamento de processes).

### Negativas
- Performance de pós-processamento (NMS, letterbox) é inferior à versão nativa do YOLOv8 em Python; aceitável para imagens individuais (<100 ms esperados no Nano).
- Imagem Docker é maior (tesseract-ocr + idiomas ~ 300 MB adicionais); aceitável em desenvolvimento local.
- Modelo YOLOv8 é licenciado sob AGPL-3.0 (Ultralytics); aceitável para trabalho acadêmico de código aberto, mas registra-se aqui a restrição. Alternativa: trocar para modelos com licença permissiva (ex.: YOLOX, Apache 2.0) se necessário.
- Dependência de Tesseract instalado; erros em inicialização se o binário não for encontrado. Mitigado por healthcheck.

## Implicações
1. **Inicialização do Worker:** modelo ONNX deve estar presente em `/models/yolov8n.onnx` (mount como `:ro`); não estar presente causa falha no `/health/ready` e o consumidor não inicia.
2. **Script de download (`deploy/vision/download-model.ps1`):** baixa o modelo de [https://github.com/ultralytics/assets/releases/download/v8.0.0/yolov8n.onnx](https://github.com/ultralytics/assets/releases/download/v8.0.0/yolov8n.onnx) e valida SHA-256. O modelo é incluído no `.gitignore` e regenerado em cada ambiente (CI, local, VPS).
3. **Tesseract no Dockerfile:** instalação via `apt-get` em imagem Debian/Ubuntu; em produção (VPS com Docker Swarm), Tesseract acompanha a imagem. Script de inicialização valida presença de `tesseract` no PATH.
4. **Modelo de licença:** esclarecer ao aluno que YOLOv8 é AGPL-3.0; código de testes e processamento é próprio (MIT ou similar). Documentar na fase 07, em `docs/adr/0011-yolo-onnx-e-tesseract.md` (este arquivo).
5. **Decisão D1 (roadmap):** C# é mantido como linguagem única do projeto. Se ONNX Runtime for impedimento crítico no ambiente VPS (ausência de bibliotecas nativas, incompatibilidade de CPU), registra-se bloqueio neste ADR com data e retoma-se discussão.

## Evidência
- Tarefa 3: testes unitários de pós-processamento YOLO (NMS, conversão de coordenadas).
- Tarefa 4: testes de invocação de Tesseract via CLI com timeout.
- Tarefa 6: Dockerfile multi-stage com Tesseract e modelo ONNX montado como `:ro`.
- Tarefa 8: validação manual com upload de imagens reais (`plant-and-mug.jpg`, `label.jpg`) resultando em análise com classes e OCR.
- Tarefa 9: testes de integração com Testcontainers (PostgreSQL + RabbitMQ) validando pipeline E2E e idempotência.
- Experimento (tarefa 11): `docs/experimentos/07-vision-processing.md` (latência de análise, throughput com múltiplas réplicas, reentrega em crash).

## Referências
- **YOLOv8 License:** [https://github.com/ultralytics/yolov8/blob/main/LICENSE](https://github.com/ultralytics/yolov8/blob/main/LICENSE) — AGPL-3.0
- **Tesseract License:** [https://github.com/UB-Mannheim/tesseract/wiki](https://github.com/UB-Mannheim/tesseract/wiki) — Apache License 2.0
- **ONNX Runtime:** [https://onnx.ai/](https://onnx.ai/)
- **Microsoft.ML.OnnxRuntime NuGet:** [https://www.nuget.org/packages/Microsoft.ML.OnnxRuntime/](https://www.nuget.org/packages/Microsoft.ML.OnnxRuntime/)
- **Spec:** `.kiro/specs/07-vision-processing/` (requisitos 2 e 3; design em `design.md`).
- **ADR 0008:** pivô para monitoramento agrícola.
- **Roadmap:** `docs/roadmap.md` (decisão D1).
