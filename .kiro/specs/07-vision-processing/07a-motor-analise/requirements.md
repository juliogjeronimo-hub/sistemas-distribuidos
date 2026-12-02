# Requisitos: 07a — Motor local de análise Vision

## Objetivo

Estabilizar o processamento de uma imagem em memória, sem RabbitMQ, PostgreSQL ou integração com o Images. A spec entrega o motor `Load → Decode → Detect → Ocr (condicional)`, pronto para ser chamado pelo consumidor da spec 07b.

## Conceito de Sistemas Distribuídos

- **Processos e threads:** inferência ONNX e OCR como etapas controladas do Worker.
- **Integração entre processos:** chamada segura ao processo externo `tesseract`.
- **Tolerância a falhas:** classificação de falhas permanentes e transitórias por etapa.
- **Evidência reproduzível:** testes unitários com fakes e um smoke test dentro da imagem Docker, com o modelo ONNX e o `tesseract` reais.

## Requisitos funcionais

1. O motor abre a imagem pela `StorageKey`, por uma porta de leitura definida na Application. Em dev, o arquivo está no volume `images-data`, montado somente leitura no Vision.
2. Arquivo inexistente, inacessível ou vazio retorna falha permanente no estágio `Load`.
3. Imagem não decodificável retorna falha permanente no estágio `Decode`, sem executar YOLO nem Tesseract.
4. O detector recebe o stream posicionado no início, executa o modelo ONNX configurado e devolve bounding boxes em pixels da imagem original.
5. Só são mantidas as classes de `Vision:Classes`, com confiança maior ou igual a `Vision:MinConfidence`. A lista inicial é `cup` e `potted plant`. Outras classes do COCO, como `vase`, não entram nesta spec.
6. **OCR condicional:** o Tesseract só é executado quando sobra pelo menos uma detecção de classe-alvo após o filtro. Sem detecção, a etapa `Ocr` não roda e o resultado não contém OCR.
7. Quando executado, o OCR recebe o stream no início, roda `tesseract` sem shell, usa os idiomas de `Vision:Ocr:Languages` (padrão `por+eng`) e aceita texto vazio como sucesso.
8. Cada estágio respeita o timeout (`Vision:StageTimeoutSeconds`) e devolve estágio, motivo e permanência da falha.
9. O resultado de sucesso contém detecções, nome e versão do modelo, duração da detecção e, quando o OCR roda, texto, idiomas e duração.
10. A ordem de execução é `Load`, `Decode`, `Detect` e, se houver alvo, `Ocr`.
11. O motor não depende de RabbitMQ, EF Core, ASP.NET nem de contratos de eventos.

## Critérios de aceite

- Testes unitários cobrem sucesso com alvo, sucesso sem alvo (OCR não executado), arquivo ausente, imagem corrompida, timeout, cancelamento, falha do detector e falha do OCR.
- Um teste verifica a ordem das etapas e o reposicionamento do stream.
- Um teste verifica que o nome do arquivo e o idioma não são montados por shell.
- `dotnet build` do Worker em Release passa com zero erros.
- A imagem Docker roda um smoke test com o modelo real e os idiomas `por` e `eng` instalados.

## Fora de escopo

- Consumo ou publicação RabbitMQ.
- Inbox, Outbox, EF Core e migrations.
- Projeção no Images.
- Precisão ou treinamento do modelo.
- OCR por região detectada.
- Classes além de `cup` e `potted plant`.
