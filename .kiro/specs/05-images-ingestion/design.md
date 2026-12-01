# Design: Envio e armazenamento de imagens

## Visão geral
O endpoint de upload faz só trabalho rápido e local: valida, grava arquivo, grava metadados e evento no Outbox, responde `202`. Um `BackgroundService` publica o Outbox no RabbitMQ. O processamento demorado fica no Vision (spec 07).

## Decisões (com links para ADRs)
- **ADR 0009 — Imagens em sistema de arquivos atrás de `IImageStorage` (decisão D2 do roadmap):** atende "arquivos na VPS" (RF-04) e é compatível com a VPS do professor desde o início. O caminho raiz vem de `Images__StoragePath`: em dev, volume nomeado `images-data`; na VPS, *bind mount* para um diretório do servidor. O Vision monta o mesmo caminho como somente leitura. Consequência: Images e Vision rodam no mesmo host. Se o professor liberar só o armazenamento da VPS (pergunta 2.1 de `docs/perguntas-professor.md`), entra um adapter MinIO/SFTP sem mudar a Application.
- **Adapter RabbitMQ compartilhado:** novo projeto técnico `AgroLens.BuildingBlocks.Messaging.RabbitMq` (conexão, publisher confirms, consumidor com ack manual, declaração de topologia). Images e Vision o usam; nenhum tipo de domínio entra nele. Justificativa: evitar duas implementações idênticas e sutis do mesmo protocolo.
- **Outbox por serviço:** tabela `outbox_messages` no banco do Images; escrita via `IOutboxWriter` no mesmo `SaveChanges` do aggregate; leitura com `FOR UPDATE SKIP LOCKED` (permite várias réplicas do Images na fase 11).
- **Horário de captura:** campo do cliente tem precedência; EXIF é *fallback*. O horário do upload nunca substitui o de captura (RF-03). EXIF não tem fuso: interpretar no fuso configurado.

## Arquitetura lógica e física
```mermaid
sequenceDiagram
    participant U as uploader (/app)
    participant G as Gateway
    participant I as Images API
    participant FS as volume images-data
    participant DB as postgres-images
    participant P as OutboxPublisher
    participant R as RabbitMQ
    U->>G: POST /images/v1/images (JWT)
    G->>I: encaminha
    I->>I: valida policy, assinatura de bytes, tamanho, capturedAt/EXIF
    I->>FS: grava yyyy/MM/dd/{id}.jpg
    I->>DB: INSERT images + outbox_messages (1 transação)
    I-->>U: 202 Accepted (Pending)
    loop a cada 1 s
        P->>DB: SELECT ... FOR UPDATE SKIP LOCKED
        P->>R: publish (confirm)
        P->>DB: marca ProcessedAt
    end
```

## Contratos
### API HTTP/gRPC
| Rota (no serviço) | Policy | Resposta |
|---|---|---|
| `POST /v1/images` (multipart `file`, `capturedAt?`) | `ImagesWrite` | `202` + `Location`; `400`; `413`; `403` |
| `GET /v1/images?from&to&page&pageSize` | `ImagesRead` | `200` `PaginatedResponse<ImageResponse>`; intervalo máx. 31 dias |
| `GET /v1/images/{id}` | `ImagesRead` | `200` / `404` |
| `GET /v1/images/{id}/content` | `ImagesRead` | `200` com `Content-Type` original / `404` |

`ImageResponse`: `id`, `capturedAt`, `capturedAtSource`, `uploadedAt`, `contentType`, `sizeBytes`, `status`, `processingError`, `detections[]`, `ocr` (os dois últimos vazios até a 07).

`RequestSizeLimit` e `FormOptions.MultipartBodyLengthLimit` configurados com o mesmo limite; Kestrel rejeita antes de ler o corpo inteiro.
### Eventos publicados / consumidos
| Evento | Routing key | Campos |
|---|---|---|
| `ImageUploadedV1` | `images.image-uploaded.v1` | `ImageId`, `StorageKey`, `ContentType`, `CapturedAt`, `Sha256` |

Exchange `agrolens.events` (topic, durável). Envelope de `messaging-rabbitmq.md`. A fila `vision.image-uploaded.v1` (quorum, DLQ `vision.image-uploaded.v1.dlq`) é declarada pelo consumidor (07); nesta spec, o teste de integração a declara.

## Modelo de dados
`images`: `id uuid pk`, `storage_key text unique`, `content_type text`, `size_bytes bigint`, `sha256 char(64)`, `captured_at timestamptz`, `captured_at_source text`, `uploaded_at timestamptz`, `uploaded_by text`, `status text`, `processing_error text null`, `xmin` (concorrência). Índice em `captured_at`.
`outbox_messages`: `id uuid pk`, `type`, `payload jsonb`, `headers jsonb`, `occurred_at`, `processed_at null`, `attempts int`, `last_error null`. Índice parcial em `processed_at is null`.

Aggregate `Image`: factory `Image.Register(...)` retorna `Result<Image>`; transições `MarkProcessing()`, `Complete(...)`, `Fail(reason)` validadas (só a partir de estados permitidos). Usadas na 07.

## Fluxos e tratamento de falhas
- **Arquivo gravado, banco falha:** handler apaga o arquivo no `catch` e relança; se a exclusão também falhar, log `Warning` com `StorageKey` (limpeza manual documentada).
- **Banco gravado, broker fora:** Outbox retém; publisher tenta com backoff exponencial (1 s → 30 s), métrica `outbox_pending`.
- **Publicado sem confirmação:** reenviado; duplicata tratada no consumidor (Inbox na 07).
- **Escrita no volume:** `FileMode.CreateNew` em arquivo temporário + `File.Move` para o nome final (evita leitura parcial pelo Vision).

## Segurança (escopos e policies)
`ImagesWrite` no upload; `ImagesRead` nas leituras. Validação por *magic bytes*; nome de arquivo do cliente ignorado; caminho calculado só a partir de `Id`, sem *path traversal*. O conteúdo é servido com `Content-Disposition: inline` e `X-Content-Type-Options: nosniff`.

## Observabilidade (métricas, logs, traces)
`images_uploaded_total{result}`, `images_upload_bytes` (histograma), `outbox_pending`, `outbox_publish_duration`. `CorrelationId` vai do request para o header da mensagem. Logs sem conteúdo de arquivo.

## Testes (unitário, integração, arquitetura, carga, caos)
- Domínio: `Image.Register` (horário futuro, campos obrigatórios), transições de estado.
- Aplicação: escolha de `capturedAt` (cliente × EXIF × ausente).
- Integração (Testcontainers PostgreSQL + RabbitMQ): upload → linha + Outbox → mensagem na fila.
- Arquitetura: NetArchTest com o projeto RabbitMq referenciado só pela Infrastructure.
- Matriz: `POST` com `alice` → 403, `bob` → 202, anônimo → 401.

## Riscos e alternativas descartadas
- **Guardar a imagem no PostgreSQL (`bytea`):** descartado pela especificação e pelo custo de backup.
- **Publicar direto no RabbitMQ no handler:** descartado; perde mensagens se o broker cair entre o commit e o publish.
- **`Task.Run` / `Channel` em memória no Images em vez de fila:** descartado; não sobrevive a restart e não permite workers em outro processo.
