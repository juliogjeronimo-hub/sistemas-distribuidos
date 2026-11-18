# Requisitos: Consulta integrada por período

> **Pré-requisito:** specs `06-climate-influxdb` e `07-vision-processing` (a `05` vem junto com a `07`). Esta spec fecha o MVP funcional; a `09` o implanta na VPS.

## Contexto
RF-08 e fluxo 6.3 da especificação: um `viewer` informa data/hora inicial e final e vê, para o período, as temperaturas do InfluxDB, as fotos capturadas no período, as detecções do YOLO, o texto do Tesseract e o estado do processamento, inclusive de fotos ainda pendentes. A associação entre foto e temperatura é **por tempo**: cada foto é ligada à medição mais próxima, sem supor correspondência exata.

Novo serviço **Monitoring** (`AgroLens.Monitoring.{Domain,Application,Infrastructure,Api}`), sem banco, que compõe as respostas de Images e Climate. O cliente `/app` do Gateway ganha a tela de consulta e o formulário de envio.

## Conceito de SD exercitado
- **Tópico da disciplina:** cliente-servidor em vários níveis e composição de serviços (chamadas paralelas, propagação de identidade); tolerância a falhas parciais (resposta degradada quando uma fonte cai); tempo em sistemas distribuídos (fusos, timestamps de fontes diferentes, associação temporal).
- **Premissas do modelo de sistema:** Images e Climate falham de forma independente; relógios das fontes podem divergir; o InfluxDB registra em UTC (a confirmar).

## Requisitos (EARS)
1. QUANDO um `viewer` chamar `GET /v1/timeline?from&to`, O SISTEMA DEVE chamar Images e Climate em paralelo, repassando o token do usuário, e devolver `temperatures[]`, `images[]` (metadados, estado, detecções, OCR) e `sources` (`climate`, `images`: `ok` ou `unavailable`).
2. O SISTEMA DEVE associar cada imagem à medição de menor `|capturedAt − timestamp|` dentro de `Monitoring:MatchToleranceMinutes` (padrão 10), informando `nearestReading` e `deltaSeconds`; fora da tolerância, `nearestReading = null`.
3. SE uma das fontes falhar ou exceder o timeout, ENTÃO O SISTEMA DEVE responder `200` com os dados da outra fonte e `sources.<fonte> = "unavailable"`; SE as duas falharem, ENTÃO DEVE responder `503`.
4. O SISTEMA DEVE validar o intervalo com as mesmas regras do Climate (`from < to`, máx. 31 dias) antes de chamar as fontes.
5. O SISTEMA DEVE paginar as imagens no Images de forma transparente até `Monitoring:MaxImages` (padrão 200) e sinalizar `imagesTruncated = true` quando houver mais.
6. QUANDO o usuário abrir `/app` e fizer login, O SISTEMA DEVE mostrar um formulário de período (entrada e exibição no fuso `America/Sao_Paulo`), uma tabela e um gráfico simples (SVG) de temperaturas, e cartões de fotos com miniatura, horário de captura, estado, detecções (com caixas desenhadas sobre a imagem) e texto OCR.
7. ONDE o token tiver a role `uploader`, a tela DEVE mostrar o formulário de envio (arquivo + horário de captura); a restrição continua garantida pelo backend.
8. ENQUANTO houver imagens `Pending`/`Processing` no resultado, a tela DEVE atualizar a consulta a cada 5 s até todas ficarem em estado final ou por no máximo 2 min.

## Critérios de aceite
- [ ] `alice`: consulta das 14h00 às 15h00 com uma foto das 14h23 retorna as medições do período e a foto ligada à medição das 14h20 (`deltaSeconds = 180`).
- [ ] `bob` → `GET /monitoring/v1/timeline` → 403; anônimo → 401.
- [ ] Climate parado → 200 com `sources.climate = "unavailable"` e imagens presentes; Images e Climate parados → 503.
- [ ] Foto recém-enviada aparece como `Pending` e muda para `Completed` sem recarregar a página.
- [ ] Fluxo ponta a ponta no navegador: login `bob` → envio → login `alice` → consulta com resultados.
- [ ] Testes unitários da associação temporal; integração com fontes simuladas (WireMock/`HttpMessageHandler` de teste) para os casos de falha parcial; arquitetura.

## Evidência / experimento
- **Hipótese:** chamadas paralelas reduzem a latência da consulta para perto da fonte mais lenta; resposta degradada mantém o sistema útil com uma fonte fora.
- **Procedimento:** k6 com 10 VUs por 2 min em `GET /v1/timeline` (1 dia de dados e 20 fotos) com chamadas sequenciais e paralelas (chave `Monitoring:ParallelFetch`); depois, parar o Climate durante 30 s.
- **Métrica de sucesso:** p95 paralelo < p95 sequencial; durante a queda, 100% de `200` degradados e nenhum `5xx`.
- **Relatório:** `docs/experimentos/08-monitoring-query.md`

## Fora de escopo
- Framework de front-end, build de JS, mapas; Grafana como tela principal.
- Cache da consulta (fase 12); gRPC (fase 14); alarmes (fase 10).
- Exportação de dados (CSV/PDF).
