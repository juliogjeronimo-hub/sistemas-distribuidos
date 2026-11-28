---
inclusion: always
---
# Produto: AgroLens

Sistema distribuído de **monitoramento agrícola** baseado em microsserviços. É um **projeto didático** da disciplina de Sistemas Distribuídos (bibliografia: Coulouris, Dollimore e Kindberg, *Sistemas Distribuídos: Conceitos e Projeto*, Bookman, 2007). O objetivo principal é demonstrar arquitetura distribuída, comunicação entre serviços, autenticação, integração com sistemas externos e processamento assíncrono; o escopo de negócio é propositalmente mínimo. Especificação completa: `docs/especificacao-monitoramento-agricola.md`. Decisão do pivô: ADR 0008.

## Serviços

| Serviço | Responsabilidade | Conceito principal |
|---|---|---|
| Images | Upload autenticado, armazenamento do arquivo e metadados (`CapturedAt`, `UploadedAt`, estado de processamento) | Cliente-servidor, arquivos distribuídos (MinIO), segurança |
| Climate | Consulta somente leitura das temperaturas no InfluxDB do professor | Integração com sistema externo, resiliência, cache |
| Vision | `Worker` que consome eventos de imagem e executa YOLO e Tesseract; persiste resultados | Processamento assíncrono, troca de mensagens, processos/threads |
| Monitoring | Consulta integrada por intervalo: temperaturas + imagens + resultados (`Timeline`) | Composição de serviços, consistência eventual |
| Alerts | Opcional: avalia condições (temperatura, objeto detectado, texto OCR) e registra alertas | Pub/sub, idempotência |

Infraestrutura de apoio: Gateway (YARP), Keycloak, RabbitMQ, um PostgreSQL por serviço, Redis, MinIO, Prometheus, Grafana. O InfluxDB pertence ao professor e é acessado somente para leitura.

## Fluxo central

`upload → análise → consulta`:

1. `uploader` envia a foto ao `Images` (`202 Accepted`; processamento `Pending`).
2. `Images` guarda o arquivo e publica `ImageUploadedV1` via Outbox.
3. `Vision` consome, executa YOLO e Tesseract e publica o resultado; o estado vai para `Completed` ou `Failed`.
4. `viewer` informa um intervalo de data/hora ao `Monitoring`, que combina `Climate` e `Images`/`Vision` em uma `Timeline`. Imagens ainda em processamento aparecem com seu estado.

A associação entre temperatura e foto é feita pelo tempo (`CapturedAt`), nunca pelo horário de upload.

## Perfis

- `viewer`: somente leitura (imagens, clima, monitoramento).
- `uploader`: envia imagens e também lê.
- Sem token: `401`. Token válido sem permissão: `403`.

## Glossário (termos de domínio em inglês no código)

- **Image**: foto enviada, com metadados e arquivo associado.
- **Detection**: objeto detectado pelo YOLO (classe, confiança, *bounding box*).
- **OcrResult**: texto reconhecido pelo Tesseract em uma imagem.
- **TemperatureReading**: medição de temperatura lida do InfluxDB.
- **Timeline**: resposta integrada, ordenada no tempo, de leituras e imagens de um intervalo.

## Regras para o agente

- Antes de propor uma funcionalidade, identificar qual conceito da disciplina ela exercita (ver `learning-objectives.md`).
- Não adicionar funcionalidades de negócio além do necessário para exercitar o conceito.
- Não treinar modelos nem escrever no InfluxDB: modelos são pré-treinados e o InfluxDB é somente leitura.
