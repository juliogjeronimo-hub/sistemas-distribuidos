# Tarefas 05: Envio e armazenamento de imagens

**Objetivo:** upload autenticado de fotos com horário de captura, arquivo no volume `images-data`, metadados no `postgres-images` e `ImageUploadedV1` publicado via Outbox no RabbitMQ.

**Ambiente:** Windows + PowerShell, .NET 10, Docker Compose. Usar `curl.exe`. Código, comentários e logs em inglês.

---

## Protocolo de execução (ler antes de começar)

1. **Retomada:** leia **apenas este arquivo**. Vá à primeira tarefa `[ ]`. Rode a *Checagem*: se já feita, marque `[x]` e siga.
2. **Uma tarefa por vez.** Ao concluir, marque `[x]` e faça o commit indicado.
3. **Economia de créditos:** sem docs extras, sem testes além dos listados, sem refatoração, sem pacotes extras além de `MetadataExtractor`, `RabbitMQ.Client` e `Testcontainers.RabbitMq`. Cada arquivo escrito uma vez, completo.
4. **Falhas:** no máximo **2 tentativas** por tarefa; persistindo, registre o erro, marque `[!]` e **pare**.
5. **Interrupção:** ao retomar, comece pela *Checagem* da primeira pendente. Não refaça `[x]`.
6. **Resposta final:** no máximo 6 linhas.

Legenda: `[ ]` pendente · `[x]` concluída · `[!]` bloqueada

---

## Caminhos reais (preencher na Tarefa 0)

- Projetos Images: `src/Images/AgroLens.Images.{Domain,Application,Infrastructure,Api}` (testes em `tests/`)
- BuildingBlocks.Messaging: `src/building-blocks/AgroLens.BuildingBlocks.Messaging` (Contracts em `src/building-blocks/AgroLens.BuildingBlocks.Contracts`)
- Compose: `deploy/docker-compose.yml` (base), `deploy/docker-compose.services.yml` (serviço `images`, linha 85), `deploy/docker-compose.override.yml` (serviço `images`, linha 51)

---

## Tarefas

- [x] **0. Mapear caminhos reais**
  - *Checagem:* seção sem `...`.
  - Commit: não necessário.

- [x] **1. Domínio: aggregate `Image`** _(Requisitos: 3, 4, 5)_
  - `Image.Register` com `Result`, `ImageStatus`, `CapturedAtSource`, transições `MarkProcessing`/`Complete`/`Fail`; `TimeProvider` para "agora".
  - *Checagem:* `Select-String src/Images/**/Image.cs -Pattern 'Register'` retorna resultado.
  - Commit: `feat(images): adiciona aggregate Image e estados de processamento`

- [x] **2. Testes de domínio** _(Requisitos: 3, 4, 5)_
  - Horário futuro rejeitado, campos obrigatórios, transições válidas e inválidas.
  - *Checagem:* `dotnet test` do projeto `AgroLens.Images.Domain.UnitTests` passa.
  - Commit: `test(images): adiciona testes do aggregate Image`

- [x] **3. Contrato `ImageUploadedV1`** _(Requisitos: 7)_
  - Record em `BuildingBlocks.Contracts` com os campos do design.
  - *Checagem:* `Select-String src/building-blocks/**/ImageUploadedV1.cs -Pattern 'record'` retorna resultado.
  - Commit: `feat(contracts): adiciona evento ImageUploadedV1`

- [x] **4. Application: caso de uso de upload** _(Requisitos: 1, 2, 3, 6, 9)_
  - Portas `IImageStorage`, `IImageRepository`, `IExifReader`, `IOutboxWriter`; `UploadImageCommand`/handler; validador (tamanho, assinatura JPEG/PNG); seleção de `capturedAt`; consultas `ListImages`, `GetImageById`, `GetImageContent`. Remover o `IImageReader` temporário da 04.
  - *Checagem:* `Select-String src/Images/**/UploadImageHandler.cs -Pattern 'IOutboxWriter'` retorna resultado.
  - Commit: `feat(images): adiciona casos de uso de envio e consulta de imagens`

- [x] **5. Adapter RabbitMQ compartilhado** _(Requisitos: 7)_
  - `AgroLens.BuildingBlocks.Messaging.RabbitMq`: conexão, topologia (`agrolens.events`), publisher com confirms, base de consumidor com ack manual e prefetch; adicionar à solution.
  - *Checagem:* `dotnet build AgroLens.slnx -c Release` sem warnings.
  - Commit: `feat(contracts): adiciona adapter RabbitMQ com publisher confirms`

- [x] **6. Infrastructure: EF, Outbox, storage, EXIF** _(Requisitos: 5, 6, 7, 8)_
  - Configurações EF de `images` e `outbox_messages`, migration `InitialImages`, `ImageRepository`, `OutboxWriter`, `OutboxPublisher` (`BackgroundService`, `SKIP LOCKED`, backoff), `LocalFileImageStorage` (temp + move), `MetadataExtractorExifReader`.
  - *Checagem:* `Get-ChildItem src/Images/**/Migrations/*InitialImages*.cs` retorna arquivo.
  - Commit: `feat(images): adiciona persistencia, outbox e armazenamento em arquivo`

- [x] **7. Endpoints e limites HTTP** _(Requisitos: 1, 2, 10, 11)_
  - Rotas do design; `RequestSizeLimit`, `FormOptions`, headers `nosniff`; mapeamento `Result` → 202/400/404/413.
  - *Checagem:* `Select-String src/Images/**/ImageEndpoints.cs -Pattern 'Policies.ImagesWrite'` retorna resultado.
  - Commit: `feat(images): expoe endpoints de upload e consulta`

- [x] **8. Compose** _(Requisitos: 6, 8)_
  - Volume `images-data` montado em `/data/images` no `images`; `images` em `internal` + `data`, `depends_on` RabbitMQ saudável; variáveis `Images__StoragePath`, `Images__MaxFileSizeBytes`, `Images__DefaultTimeZone`, `RabbitMq__*`; limite do Kestrel e do YARP para 10 MB.
  - *Checagem:* `docker compose ... config` mostra `images-data`.
  - Commit: `feat(infra): adiciona volume de imagens e broker ao servico images`

- [x] **9. Subir e validar** _(Requisitos: 1, 2, 3, 8, 10)_
  - `bob`: JPEG com `capturedAt` → 202; sem campo e sem EXIF → 400; `.txt` → 400; 11 MB → 413. `alice`: `POST` → 403, `GET ?from&to` → 200 com a imagem. Mensagem na fila de teste.
  - Se falhar: `docker compose logs images rabbitmq --tail 40`.

- [x] **10. Testes de integração e arquitetura** _(Requisitos: 1, 7, 11)_
  - Testcontainers PostgreSQL + RabbitMQ: upload → linha → mensagem. NetArchTest atualizado. Matriz do `POST`.
  - *Checagem:* `dotnet test AgroLens.slnx` passa.
  - Commit: `test(images): adiciona integracao de upload com outbox e broker`

- [x] **11. ADR 0009** _(Requisitos: 6)_
  - `docs/adr/0009-imagens-em-volume-local.md`.
  - *Checagem:* `Test-Path docs/adr/0009-imagens-em-volume-local.md`.
  - Commit: `docs(adr): registra armazenamento de imagens em volume local`

- [x] **12. Experimento e relatório** _(Requisitos: 7, 8)_
  - Procedimento do requirements (30 uploads, broker parado entre a 10ª e a 20ª). Relatório `docs/experimentos/05-images-ingestion.md`.
  - *Checagem:* `Test-Path docs/experimentos/05-images-ingestion.md`.
  - Commit: `docs(images): registra experimento de upload com broker indisponivel`

- [x] **13. Fechamento**
  - Resumo de até 6 linhas.
  - Resumo: upload autenticado (`202`/`400`/`403`/`413`), arquivo em `images-data`, metadados no `postgres-images` e `ImageUploadedV1` via Outbox; 44/44 testes; experimento com broker parado sem perda (Outbox zerado em 29,1 s).
  - Pendências: avisos NU1902/NU1903 em pacotes NuGet; métrica `outbox_pending` não implementada; `AgroLens.Images.Domain.UnitTests` fora do `AgroLens.slnx`; `IEventBus` restrito a `class`.
  - Commit final, se restar algo: `chore(images): conclui envio de imagens da fase 05`

---

## Registro de execução

| Data/hora | Tarefa | Situação | Observação |
|---|---|---|---|
| - | 1 | Bloqueada | Código escrito em `Domain/Images/`; sem diagnósticos no editor. Terminal não retornou saída (build, Select-String e commit não verificados). |
| - | 4 | Bloqueada | Código escrito em `Application/UseCases/Images/` e `Abstractions/`; `IImageReader`/`EmptyImageReader` removidos; diagnósticos do editor limpos; checagem `IOutboxWriter` confirmada por grep. Terminal sem saída: build, testes e commit `feat(images): adiciona casos de uso de envio e consulta de imagens` não executados. |
| - | 6 | Bloqueada | Código escrito em `Infrastructure/{Data,Outbox,Storage,Exif}`; migration `InitialImages` e snapshot escritos à mão (`dotnet ef` não gerou arquivos). Último build com log: só CA1852 no snapshot (corrigido com `sealed`). Rebuild e commit não confirmados: terminal não executa comandos encadeados nem grava logs. |
| - | 6 | Concluída | Migration `InitialImages` regenerada com `dotnet ef` (mesmo DDL da versão manual, que foi descartada). `Migrations/*.cs` marcado como `generated_code` no `.editorconfig`. `IEventBus` passou a `where TEvent : class` (`IIntegrationEvent` não tinha implementações). |
| - | 9 | Concluída | Imagem do `images` (Dockerfile da 8) reconstruída e `healthy`. Corrigidos: realm sem client scope `basic` (token sem `sub` → `401` no upload) e `ListByCapturedAtAsync` enviando `DateTimeOffset` com offset ao Npgsql (`500`). Validado: `bob` 202/400/400/413, anônimo 401, `alice` POST 403 e GET lista/id/content 200, arquivo no volume, mensagem em `vision.image-uploaded.v1`. |
| - | 10 | Concluída | `UploadPipelineTests` (Testcontainers PostgreSQL + RabbitMQ): upload → linha em `images` e `outbox_messages` → mensagem em `vision.image-uploaded.v1`; matriz `bob` 202, `alice` 403, anônimo 401, sem `capturedAt` 400, `.txt` 400. NetArchTest: adapter RabbitMQ só na Infrastructure. Corrigidas falhas antigas: `ImagesApiFactory` usava `ConfigureAppConfiguration` (lido tarde demais) e não aplicava migrations; `/metrics` (OpenTelemetry/Prometheus) voltou ao `Program.cs`; testes de `CorrelationId` usam `/health/live` no lugar do `/v1/ping` removido. `dotnet test AgroLens.slnx`: 44/44. |
| - | 11 | Concluída | ADR `0009-imagens-em-volume-local.md` revisado sem ajustes (contexto, conceito, decisão, alternativas, consequências, evidência). Commit `751e628`. |
| - | 12 | Concluída | 30 uploads de `bob` pelo Gateway, broker parado antes do 11º e religado antes do 21º: 30 × `202`, Outbox zerado 29,1 s após religar, +30 mensagens na fila. Métrica `outbox_pending` não existe no código; Outbox medido por SQL. Relatório em `docs/experimentos/05-images-ingestion.md`. |
