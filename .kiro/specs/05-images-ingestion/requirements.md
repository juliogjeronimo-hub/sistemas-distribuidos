# Requisitos: Envio e armazenamento de imagens

> **Pré-requisito:** spec `04-domain-pivot-auth-profiles` (serviço Images, policies `ImagesRead`/`ImagesWrite`). A `07` consome o evento publicado aqui.

## Contexto
RF-03 e RF-04 da especificação: um usuário `uploader` envia uma foto; o backend valida permissão e arquivo, registra metadados (principalmente o **horário de captura**, distinto do horário de recebimento), guarda o arquivo na VPS, separado do InfluxDB, e **enfileira** o processamento sem esperar a análise terminar.

Esta spec implementa o aggregate `Image`, a porta `IImageStorage` com adapter de sistema de arquivos, o Outbox (já previsto em `BuildingBlocks.Messaging`), o adapter RabbitMQ e o evento `ImageUploadedV1`.

## Conceito de SD exercitado
- **Tópico da disciplina:** troca de mensagens e middleware (desacoplamento no tempo entre upload e processamento); atomicidade local + entrega assíncrona (Outbox); armazenamento de arquivos separado dos metadados.
- **Premissas do modelo de sistema:** falhas por *crash* do broker ou do serviço; mensagens podem ser entregues mais de uma vez (*at-least-once*); relógio do cliente não é confiável e pode estar em outro fuso.

## Requisitos (EARS)
1. QUANDO um `uploader` enviar `POST /v1/images` (multipart: `file`, `capturedAt` opcional em ISO 8601 com offset), O SISTEMA DEVE responder `202 Accepted` com `Location: /v1/images/{id}` e corpo `{ id, status: "Pending" }`.
2. O SISTEMA DEVE aceitar somente JPEG e PNG, identificados pela assinatura de bytes (não pela extensão nem pelo `Content-Type`), até `Images:MaxFileSizeBytes` (padrão 10 MB); fora disso, `400` (tipo) ou `413` (tamanho).
3. O SISTEMA DEVE definir o horário de captura pelo campo `capturedAt`; na ausência dele, pelo EXIF `DateTimeOriginal` interpretado no fuso `Images:DefaultTimeZone` (padrão `America/Sao_Paulo`); SE nenhum existir, ENTÃO DEVE responder `400` sem gravar nada.
4. SE `capturedAt` estiver mais de 5 minutos no futuro em relação ao relógio do servidor, ENTÃO O SISTEMA DEVE responder `400`.
5. O SISTEMA DEVE registrar `Id` (Guid v7), `StorageKey`, `ContentType`, `SizeBytes`, `Sha256`, `CapturedAt` (UTC), `CapturedAtSource` (`Client`/`Exif`), `UploadedAt` (UTC), `UploadedBy` (`sub`) e `Status` (`Pending`, `Processing`, `Completed`, `Failed`).
6. O SISTEMA DEVE gravar o arquivo com nome gerado no servidor (`yyyy/MM/dd/{id}.{ext}`), nunca com o nome enviado pelo cliente.
7. O SISTEMA DEVE gravar o `Image` e o `ImageUploadedV1` no Outbox na mesma transação; o publisher DEVE publicar com *publisher confirms* e marcar a mensagem como enviada só após a confirmação.
8. ENQUANTO o RabbitMQ estiver indisponível, O SISTEMA DEVE continuar aceitando uploads e acumular as mensagens no Outbox.
9. SE a gravação no banco falhar após o arquivo ser salvo, ENTÃO O SISTEMA DEVE apagar o arquivo (ou registrá-lo como órfão para limpeza) e responder `500` em `ProblemDetails`.
10. QUANDO um `viewer` chamar `GET /v1/images?from&to&page&pageSize` ou `GET /v1/images/{id}`, O SISTEMA DEVE devolver os metadados filtrados por `CapturedAt`, ordenados por `CapturedAt`; e `GET /v1/images/{id}/content` DEVE devolver o arquivo.
11. QUANDO um `viewer` chamar `POST /v1/images`, O SISTEMA DEVE responder `403`.

## Critérios de aceite
- [ ] Upload de JPEG com `capturedAt` → 202; com EXIF e sem campo → 202 com `CapturedAtSource = Exif`; sem nenhum → 400.
- [ ] Arquivo `.txt` renomeado para `.jpg` → 400; arquivo de 11 MB → 413.
- [ ] Arquivo presente no volume `images-data` e linha em `images` com `Status = Pending`.
- [ ] Mensagem `images.image-uploaded.v1` visível na fila de teste `vision.image-uploaded.v1` (RabbitMQ Management).
- [ ] Com RabbitMQ parado, uploads seguem 202; ao religar, o Outbox esvazia sem perda.
- [ ] `GET /v1/images?from&to` encontra a imagem pelo horário de captura.
- [ ] Testes de domínio, integração (Testcontainers: PostgreSQL + RabbitMQ) e arquitetura passam.

## Evidência / experimento
- **Hipótese:** com Outbox, a disponibilidade do upload não depende da disponibilidade do broker, e nenhuma mensagem se perde quando o broker volta.
- **Procedimento:** enviar 30 imagens em sequência; parar o RabbitMQ após a 10ª; religar após a 20ª. Registrar status HTTP, tamanho do Outbox pendente (métrica) ao longo do tempo e mensagens na fila ao final.
- **Métrica de sucesso:** 30 respostas 202; 30 mensagens na fila; latência do upload sem degradação perceptível durante a queda.
- **Relatório:** `docs/experimentos/05-images-ingestion.md`

## Fora de escopo
- Processamento YOLO/OCR e atualização de estado (spec 07).
- MinIO (fase 13); miniaturas; exclusão ou edição de imagens.
- Antivírus de arquivos; deduplicação por `Sha256` (o hash fica registrado para uso futuro).
