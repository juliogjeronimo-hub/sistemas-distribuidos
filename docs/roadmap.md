# Roadmap: AgroLens

> **Status:** v2.1 (pivô de domínio + decisões D1 e D2). Substitui o roadmap de e-commerce anterior.
> **Perguntas em aberto:** `docs/perguntas-professor.md`.
> **Fonte dos requisitos:** `docs/especificacao-monitoramento-agricola.md` (consolidação do briefing e das aulas).
> **Nome:** **AgroLens** (renomeação feita na spec `.kiro/specs/03-rename-agrolens/`; o código usa o prefixo `AgroLens`).

Cada fase corresponde a uma pasta em `.kiro/specs/`. Toda spec declara **Conceito de SD exercitado** e **Evidência / experimento** (regra de `learning-objectives.md`).

## 1. O que muda

O sistema deixa de ser um e-commerce (catálogo, estoque, pedido, pagamento) e passa a ser um **sistema distribuído de monitoramento agrícola**:

1. Usuários com perfil de envio (`uploader`) enviam fotos com horário de captura.
2. As fotos ficam em arquivos na VPS; os metadados, no PostgreSQL do serviço dono.
3. Um worker processa cada foto em segundo plano com **YOLO** (detecção de objetos) e **Tesseract** (OCR).
4. As temperaturas são lidas, somente leitura, do **InfluxDB do professor**.
5. Usuários com perfil de consulta (`viewer`) escolhem um intervalo de data/hora e veem temperaturas, fotos e resultados das análises.
6. Alarmes são opcionais (pontuação extra).

## 2. O que é reaproveitado

| Item existente | Situação | Uso no AgroLens |
|---|---|---|
| Keycloak 26, realm, clients `agrolens-web` (Authorization Code + PKCE) e `agrolens-cli` | **Mantido** | Renomeados (spec 03); roles e scopes trocados (spec 04) |
| `AgroLens.BuildingBlocks.Auth` (JwtBearer, policies escopo + papel, claim `roles`) | **Mantido** | Policies novas: `ImagesRead`, `ImagesWrite`, `ClimateRead`, `MonitoringRead` |
| Gateway YARP, `/me`, cliente `/app` em JS puro com PKCE | **Mantido** | `/app` vira a tela de consulta e de envio |
| Validação 401/403, matriz de autorização, `TestTokenGenerator` | **Mantido** | Matriz refeita com `viewer` e `uploader` |
| Serviço Catalog (4 camadas, Result, handlers sem mediator, decorators Scrutor, FluentValidation, EF Core + Npgsql, migrations, `PendingMigrationsHealthCheck`, CorrelationId, OpenTelemetry) | **Reaproveitado como esqueleto** | Movido com `git mv` para o serviço **Images** (spec 04); domínio `Product`/`Money` removido |
| `postgres-catalog` (PostgreSQL 17, rede `data`, healthcheck) | **Reaproveitado** | Vira `postgres-images` |
| `AgroLens.BuildingBlocks.Messaging` (`IEventBus`, Outbox, Inbox) e `Contracts` (`EventEnvelope`) | **Mantido e implementado** | Upload publica `ImageUploadedV1` via Outbox (spec 05) |
| RabbitMQ 4 (filas quorum) | **Mantido** | Fila de processamento de imagens |
| Prometheus + Grafana | **Mantido** | Métricas de fila, tempo de análise, latência; Grafana segue opcional para a disciplina |
| Redis | **Mantido, sem uso no MVP** | Cache de consultas fechadas ao InfluxDB (fase 12) |
| Compose (`edge`/`internal`/`data`, limites de CPU/memória), CI, Postman | **Mantido** | Atualizados por spec |
| Specs `01*`, `02`, `02a`, `02b` | **Histórico** | Continuam válidas como registro do que foi feito |
| Spec `02c-inventory-base` | **Cancelada** | Não implementada; marcada como cancelada na spec 04 |
| Roadmap antigo (Saga, Payments, Notifications, Orders) | **Descartado** | Conceitos de SD redistribuídos (tabela da seção 6) |

## 3. Stack: o que entra e o que fica

A stack de `tech.md` é mantida, **inclusive C# no processamento de imagens**. Regra do grupo: a stack só muda se ela impedir um requisito. Nenhuma ferramenta já integrada precisa ser trocada. Entram componentes **novos** (não são migrações):

| Necessidade da especificação | Escolha proposta | Observação |
|---|---|---|
| Ler temperaturas do InfluxDB | `HttpClient` tipado chamando a API HTTP do InfluxDB, com `Microsoft.Extensions.Http.Resilience` | Evita depender do SDK oficial e reaproveita o Polly da stack. Versão do InfluxDB ainda desconhecida: adapter por versão atrás de `ITemperatureReader` |
| InfluxDB para desenvolvimento | Container `influxdb:2.7` só no profile `dev`, carregado com a amostra | Nunca escrever no InfluxDB do professor |
| YOLO pré-treinado | `Microsoft.ML.OnnxRuntime` + modelo YOLO COCO (80 classes) exportado para ONNX, em C# | **Decidido:** C#. Python descartado enquanto o C# não for impedimento |
| OCR | Binário `tesseract-ocr` (pacotes `por` e `eng`) instalado na imagem do worker, chamado por processo com timeout | Sem wrapper nativo; o binário é a interface |
| Decodificar imagem e EXIF | `SixLabors.ImageSharp` e `MetadataExtractor` | |
| Arquivos de imagem na VPS | Porta `IImageStorage` com adapter de sistema de arquivos. Caminho raiz configurável (`Images__StoragePath`): em dev, volume nomeado `images-data`; na VPS, *bind mount* para um diretório do servidor. Images grava, Vision lê (somente leitura) | **Decidido:** compatível com a VPS do professor desde o início (seção 8). MinIO é contingência, não plano |

### Compatibilidade com a VPS do professor

Tudo o que depende do ambiente do professor fica em configuração, nunca em código ou em compose fixo:

| Ponto de contato | Configuração | Dev (local) | VPS (fase 09) |
|---|---|---|---|
| Arquivos de imagem | `Images__StoragePath` | volume `images-data` | diretório da VPS (ex.: `/srv/agrolens/images`) via *bind mount* |
| InfluxDB | `Influx__Url`, `Influx__ApiVersion`, `Influx__Org`, `Influx__Bucket`, `Influx__Measurement`, `Influx__Field`, `Influx__Token` | container `influxdb` (profile `dev`) | endereço e token somente leitura do professor |
| Emissor dos tokens | `Auth__ValidIssuer`, `KC_HOSTNAME` | `http://localhost:8180` | domínio/IP público da VPS com HTTPS |
| Portas expostas | `docker-compose.override.yml` (dev) × `docker-compose.vps.yml` (produção) | todas as de dev | só a borda (Gateway e Keycloak, atrás de proxy TLS) |
| Recursos | `cpus`/`mem_limit` por serviço | valores atuais | ajustados à capacidade da VPS (pergunta ao professor) |

O mesmo `docker-compose.yml` + `docker-compose.services.yml` sobe nos dois ambientes; muda só o arquivo de *override* e o `.env` (não versionado). As specs 05, 06 e 09 seguem esta tabela.

Se o professor não permitir rodar os serviços na VPS e só liberar o armazenamento dela, o adapter local deixa de servir. Nesse caso entra um segundo adapter de `IImageStorage` (MinIO na VPS, já previsto na stack, ou SFTP) sem mudar a Application. A pergunta está em `docs/perguntas-professor.md`.

## 4. Arquitetura alvo do MVP

```mermaid
flowchart LR
    U[Navegador /app<br/>viewer ou uploader] -->|HTTPS + JWT| G[Gateway YARP]
    U -->|Auth Code + PKCE| K[Keycloak]
    G --> I[Images API]
    G --> C[Climate API]
    G --> M[Monitoring API]
    M -->|HTTP + token do usuário| I
    M -->|HTTP + token do usuário| C
    I --> PI[(postgres-images)]
    I --> V[(volume images-data)]
    I -->|Outbox → ImageUploadedV1| R[[RabbitMQ]]
    R --> W[Vision Worker<br/>YOLO + Tesseract]
    W --> V
    W --> PV[(postgres-vision)]
    W -->|Outbox → ImageAnalyzedV1| R
    R -->|ImageAnalyzedV1| I
    C -->|somente leitura| X[(InfluxDB do professor)]
```

| Serviço | Responsabilidade | Conceito principal |
|---|---|---|
| Gateway | Entrada única, validação de JWT, `/app`, `/me` | Cliente-servidor, segurança, transparência de localização |
| Images | Upload, validação, arquivo, metadados, estado do processamento, projeção dos resultados | Arquivos, consistência eventual, Outbox |
| Vision (worker) | Consome a fila, executa YOLO e Tesseract, publica resultados | Processos/threads, competing consumers, at-least-once + idempotência, cgroups |
| Climate | Lê temperaturas do InfluxDB externo | Integração com sistema externo, timeouts, circuit breaker |
| Monitoring | Consulta integrada por período (composição de Images + Climate) e associação temporal | Composição de serviços, falha parcial, tempo e fuso horário |
| Alerts (opcional) | Avalia regras e registra alertas | Pub/sub, comunicação em grupo |

## 5. Fases

### MVP (entrega mínima da especificação)

| # | Spec | Entregas | Conceito de SD | Evidência |
|---|---|---|---|---|
| 03 | `03-rename-agrolens` | Nome antigo → AgroLens em código, realm, compose, CI, docs | Gerenciamento; identidade de emissor (`iss`/`aud`) | Token do realm antigo rejeitado com 401; `git grep` do nome antigo vazio fora do histórico |
| 04 | `04-domain-pivot-auth-profiles` | Remove e-commerce; Catalog → esqueleto Images; roles `viewer`/`uploader`; scopes e policies novos | Segurança: autorização distribuída, defesa em profundidade | Matriz 401/403/200; viewer não escreve |
| 05 | `05-images-ingestion` | `POST /v1/images`, arquivo no volume, metadados, horário de captura (cliente/EXIF), Outbox + RabbitMQ | Desacoplamento no tempo, Outbox, arquivos | Upload responde 202 com RabbitMQ parado; nada se perde ao voltar |
| 06 | `06-climate-influxdb` | Serviço Climate, `GET /v1/temperatures`, InfluxDB local com amostra | Integração externa, tolerância a falhas | Latência/queda injetadas no InfluxDB: timeout e circuito aberto medidos |
| 07 | `07-vision-processing` | Worker com YOLO + Tesseract, estados `Pending → Processing → Completed/Failed`, resultados no Images | Competing consumers, at-least-once, idempotência, cgroups | Matar o worker no meio: reentrega sem resultado duplicado; vazão com 1 e 2 réplicas |
| 08 | `08-monitoring-query` | `GET /v1/timeline`, foto ↔ medição mais próxima, tela de consulta e envio em `/app` | Composição, falha parcial, tempo | Climate parado: resposta 200 degradada; p95 paralelo × sequencial |
| 09 | `09-vps-deploy` | `docker-compose.vps.yml`, `.env` de produção, *bind mount* do diretório de imagens, segredos por ambiente, só Gateway e Keycloak expostos atrás de TLS | Arquitetura física, segurança operacional | Fluxo ponta a ponta na VPS com o InfluxDB real; varredura de portas expostas |

### Diferencial e aprofundamento (após o MVP)

| # | Spec | Entregas | Conceito de SD | Evidência |
|---|---|---|---|---|
| 10 | `10-alerts` | Serviço Alerts: regra de temperatura e/ou objeto detectado; deduplicação | Pub/sub, comunicação em grupo, idempotência | Evento duplicado não gera alerta duplicado |
| 11 | `11-high-availability` | Réplicas de Images e Vision, balanceamento no YARP | Alta disponibilidade, balanceamento | k6 antes/depois; derrubar réplica |
| 12 | `12-cache-consistency` | Cache Redis de intervalos fechados no Climate | Replicação, consistência | Janela de obsolescência medida |
| 13 | `13-distributed-files` | `IImageStorage` com MinIO (antecipada para o MVP só se o professor não liberar a execução dos serviços na VPS; ver D2) | Arquivos distribuídos | Upload/leitura com nó indisponível |
| 14 | `14-grpc` | Monitoring → Climate por gRPC | Invocação remota | Latência e payload × REST |
| 15 | `15-sync-and-os` | Lamport nos eventos, limites de CPU no Vision | Sincronização, suporte de SO | Ordenação de eventos; vazão × CPU |
| 16 | `16-vms-swarm` | Stack em 2–3 VMs | Arquitetura física | Failover entre nós |
| 17 | `labs/*` | Laboratórios avulsos | P2P, grupo, IPC, grades | Relatórios curtos |

Ordem obrigatória do MVP: 03 → 04 → 05 → (06 em paralelo com 05) → 07 → 08 → 09. A 06 depende só da 04.

## 6. Passo a passo da implementação básica

Cada passo remete à spec onde está detalhado. Os critérios de aceite da seção 12 da especificação aparecem entre colchetes.

1. **Renomear para AgroLens (spec 03).** `git mv` dos projetos, namespaces, `AgroLens.slnx`, realm `agrolens`, audience `agrolens-api`, clients `agrolens-web`/`agrolens-cli`, compose `name: agrolens`, CI, Postman, steering. Validar que o ambiente sobe e que a suíte atual passa.
2. **Pivô de domínio e perfis (spec 04).** Remover `Product`, `Money`, handlers, endpoints, migration e testes de catálogo. Mover Catalog → Images mantendo o que é técnico. No realm: roles `viewer` e `uploader`, scopes `images.read`, `images.write`, `climate.read`, `monitoring.read`, auto-cadastro desligado. Usuários de dev: `alice` (viewer) e `bob` (uploader). Policies novas no `BuildingBlocks.Auth`. Reescrever `product.md`, `ideia-do-projeto.md` e `mapa-disciplina.md`. ADR 0008. [autenticação, perfis, cliente não escreve]
3. **Upload (spec 05).** `POST /v1/images` multipart (`file`, `capturedAt` opcional). Validar tipo (JPEG/PNG por assinatura de bytes), tamanho (10 MB) e horário de captura (campo do cliente; senão EXIF; senão 400). Gravar arquivo com chave gerada no servidor, gravar `Image` com `Pending` e o `ImageUploadedV1` no Outbox na mesma transação. Responder `202` com `Location`. Implementar o publisher do Outbox e o adapter RabbitMQ. [envio, armazenamento, horário de captura]
4. **Temperaturas (spec 06).** Serviço Climate com `ITemperatureReader` sobre a API HTTP do InfluxDB, intervalo validado (máx. 31 dias), timeout, retry e circuit breaker. InfluxDB local com a amostra do professor (ou dados sintéticos até ela chegar). [backend consulta o InfluxDB]
5. **Processamento (spec 07).** Worker Vision consome `ImageUploadedV1` (Inbox, prefetch 1, ack manual), publica `ImageProcessingStartedV1`, roda YOLO filtrando as classes configuradas (inicialmente `potted plant` e `cup`), roda Tesseract, grava a análise e publica `ImageAnalyzedV1` ou `ImageAnalysisFailedV1` via Outbox. Images consome e atualiza estado e resultados. [YOLO, Tesseract, resultados associados]
6. **Consulta integrada (spec 08).** Monitoring chama Images e Climate em paralelo, repassando o token do usuário, associa cada foto à medição mais próxima (tolerância configurável) e informa fontes indisponíveis. `/app` ganha formulário de período, tabela/gráfico de temperaturas, cartões de fotos com detecções, texto OCR e estado; usuários `uploader` veem o formulário de envio. [consulta por intervalo, temperaturas e fotos, pendentes visíveis]
7. **Implantação (spec 09).** `docker-compose.vps.yml` sobre os mesmos arquivos base, `.env` não versionado, `Images__StoragePath` apontando para o diretório da VPS por *bind mount*, token do InfluxDB somente leitura, apenas Gateway e Keycloak expostos, TLS no proxy de borda. Antes do deploy, ensaiar o mesmo arquivo de *override* numa VM local. [funciona com o ambiente do professor]

## 7. Rastreabilidade: critérios de aceite da especificação → spec

| Critério (seção 12 da especificação) | Spec |
|---|---|
| Usuário consegue autenticar-se | já entregue (02a), mantido em 03/04 |
| Perfis com permissões diferentes | 04 |
| Cliente sem permissão não envia nem altera | 04, 05 |
| Usuário autorizado envia foto | 05 |
| Foto armazenada na VPS | 05, 09 |
| Horário de captura registrado e consultável | 05 |
| YOLO executado | 07 |
| Tesseract executado | 07 |
| Resultados associados à imagem | 07 |
| Backend consulta o InfluxDB do professor | 06, 09 |
| Cliente consulta intervalo de data/hora | 08 (coberto) |
| Resposta com temperaturas e fotos do período | 08 (coberto) |
| Resultados mostrados, inclusive pendentes | 07, 08 (coberto na 08) |
| Funciona com amostra local e com o ambiente do professor | 06, 09 |

> **Fase 08 (2026-12-03):** os critérios marcados como cobertos têm evidência na validação ponta a ponta (tarefa 8), nos testes de integração e arquitetura do Monitoring e em `docs/experimentos/08-monitoring-query.md` (Climate parado: 100 % `200` degradados, nenhum `5xx`). Pendentes: prints da tela (`docs/experimentos/img/08-*.png`) e a comparação de p95 paralelo × sequencial, que ficou inconclusiva (395 × 385 ms, diferença menor que a variação entre rodadas). Somente a amostra local foi usada; o ambiente do professor fica para a spec 09.

## 8. Decisões

### Tomadas pelo grupo

| # | Decisão | Consequência |
|---|---|---|
| D1 | **Processamento de imagens em C#** (ONNX Runtime + Tesseract por processo). A stack só muda se ela impedir um requisito. | Python descartado. A spec 07 não tem mais bloqueio de decisão. Se o ONNX Runtime não rodar o modelo escolhido na VPS (CPU, memória, glibc), o caso é registrado como impedimento e volta ao grupo |
| D2 | **Armazenamento compatível com a VPS do professor desde o início.** Adapter de sistema de arquivos com caminho configurável; em dev, volume nomeado; na VPS, *bind mount* para um diretório do servidor. | Specs 05, 06 e 09 seguem a tabela "Compatibilidade com a VPS do professor" (seção 3). MinIO deixa de ser plano e vira contingência, caso só o armazenamento da VPS seja liberado. A fase 13 só é feita se sobrar tempo |

### Pendentes com o professor

As perguntas estão em `docs/perguntas-professor.md`, agrupadas por tema, com a decisão que cada uma destrava, a spec afetada e a suposição usada até a resposta. As que **bloqueiam** o MVP:

| Pergunta | Bloqueia |
|---|---|
| Dados de acesso e esquema do InfluxDB (versão, URL, bucket, measurement, campos, fuso, token) | 06 contra o ambiente real; 09 |
| Acesso à VPS: SO, Docker, recursos, portas, domínio/HTTPS, rede até o InfluxDB | 09; tamanho da imagem do Vision (07) |
| Classes YOLO definitivas | validação final da 07 (a lista é configuração; não bloqueia o código) |
| Fonte oficial do horário da foto | regra final da 05 (a suposição atual é cliente, depois EXIF) |

## 9. Laboratórios

Os laboratórios em `labs/` (P2P, multicast ordenado, sockets, relógios, mini-DFS, grade, mini-RPC) não dependem do domínio e continuam como antes. Mapa completo: `docs/mapa-disciplina.md` (reescrito na spec 04).
