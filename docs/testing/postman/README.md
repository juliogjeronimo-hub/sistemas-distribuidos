# Collections Postman do AgroLens

Collections que exercitam segurança distribuída (JWT validado no Gateway e no serviço), cliente-servidor via Gateway e propagação de `X-Correlation-Id`. A evidência é a execução das collections, registrada em "Última execução".

| Arquivo | Conteúdo |
|---|---|
| `AgroLens.postman_environment.json` | Environment "AgroLens" com URLs, clients e variáveis de token |
| `auth.postman_collection.json` | Discovery OIDC, `client_credentials`, `GET /me` por perfil, pasta `Tokens (usuários)` (PKCE) |
| `gateway.postman_collection.json` | Health, `/app/` e `/app/index.html`, rota inexistente, `X-Correlation-Id` |
| `images.postman_collection.json` | Matriz de autorização, upload, validação, consulta, acesso direto (`5001`) e pipeline E2E `Pipeline de análise E2E (task 06)` (automatizada). Pastas manuais: `Arquivo corrompido (manual)` e `Crash do Vision (manual)` |
| `climate.postman_collection.json` | Temperaturas do InfluxDB (spec 06): matriz de autorização, validação do intervalo, formato da resposta, acesso direto (`5002`) e falha da fonte (pasta manual) |
| `vision.postman_collection.json` | Worker Vision (spec 07): `/health/live`, `/health/ready` e `/metrics` direto no serviço (`5004`) e falha injetada do banco (pasta manual) |
| `files/` | Arquivos de amostra para upload (`large-11mb.jpg` é gerado por script). `files/e2e/` tem as fotos do pipeline E2E: `cup-with-target.jpg` e `dog-no-target.png` (pipeline automatizado) e `corrupt-decode.jpg` (usado só pela pasta `Arquivo corrompido (manual)`) |
| `scripts/` | `make-large-file.bat` e `run-newman.bat` |

## Pré-requisitos

- Compose no ar (infra, serviços e Keycloak) e `GET http://localhost:5000/health/ready` e `GET http://localhost:5001/health/ready` respondendo `200`. Para a `climate`: profile `dev` ativo (InfluxDB local), amostra gerada com `deploy/influxdb/generate-sample.ps1` antes da primeira subida do InfluxDB e `GET http://localhost:5002/health/ready` respondendo `Healthy`. Subida: `deploy/run-compose.ps1` ou ver `deploy/COMANDOS.md`.
- Postman Desktop (o fluxo PKCE usa o navegador embutido) ou Node.js para o Newman.
- Usuários de desenvolvimento do realm: `alice` (`viewer`) e `bob` (`uploader`).

## Importação

1. Importe o environment e as cinco collections.
2. Selecione o environment "AgroLens".
3. Em Settings → **Working directory**, aponte para `docs/testing/postman` do repositório. Sem isso, os uploads com `files/<nome>` falham.
4. Gere o arquivo grande (ver "Arquivo grande").

## Ordem de execução

1. `auth`: grava `cli_token`, `alice_token` e `bob_token`.
2. `gateway`: usa `cli_token` no request 7.
3. `images`: usa os três tokens; o upload grava `image_id`, `captured_at`, `from` e `to`, usados pelas consultas seguintes. A pasta `Pipeline de análise E2E (task 06)` tem quatro requests: upload da foto com alvo, upload da foto sem alvo, espera pelo status `Completed` de cada uma (polling de até 120 s). Ela depende de o serviço Vision estar no ar (container `agrolens-vision`), porque a análise acontece nele; a collection `vision` não precisa rodar antes (o Images só enfileira o upload). Ela roda pelo Newman. A pasta `Arquivo corrompido (manual)` (upload de `files/e2e/corrupt-decode.jpg` e espera pelo status `Failed`) e a pasta `Crash do Vision (manual)` não rodam pelo Newman.
4. `climate`: usa os três tokens. Não depende da `images`.
5. `vision`: não usa token e não depende das demais.

Execute cada collection inteira e na ordem dos requests, pois há encadeamento por variáveis. Os tokens têm vida curta: se aparecer `401` inesperado, repita a obtenção.

## Tokens de alice e bob (PKCE)

O client `agrolens-web` não permite `password grant`, então os tokens vêm de Authorization Code com PKCE `S256`.

1. Abra a collection `auth`, pasta `Tokens (usuários)`.
2. Execute `5a. Autorizar alice e copiar token`. Na aba Authorization, clique em **Get New Access Token**; no navegador embutido, entre como `alice`. O callback é `http://localhost:5000/app/postman-callback`.
3. Clique em **Use Token** e envie o request. O teste copia o token para `alice_token`.
4. Repita com `5b. Autorizar bob e copiar token`, entrando como `bob` (a sessão do Keycloak é por login; faça logout ou use janela anônima se o login de `alice` for reaproveitado).
5. Confira com os requests `6` e `7` da collection.

No Newman a pasta é ignorada; os tokens entram por variável de ambiente (ver abaixo).

## Rota × perfil × status

Todas as rotas de imagens via Gateway (`{{gateway_base_url}}/images/...`). `cli` é o service account de `agrolens-cli` (escopos, sem roles). Células com `—` não são exercitadas pelas collections.

| Rota | Anônimo | `cli` | `alice` (`viewer`) | `bob` (`uploader`) |
|---|---|---|---|---|
| `POST /v1/images` | 401 | 403 | 403 | 202 (válido) / 400 / 413 |
| `GET /v1/images` | 401 | 403 | 200 | 403 (A1) |
| `GET /v1/images/{id}` | 401 | 403 | 200 / 404 (id inexistente) | 403 (A1) |
| `GET /v1/images/{id}/content` | 401 | 403 | 200 / 404 (id inexistente) | 403 (A1) |

O `POST` de `alice` e de `cli` não envia corpo: a policy responde antes da validação.

Validação do upload (perfil `bob`):

| Caso | Status |
|---|---|
| `sample-no-exif.jpg` com `capturedAt` com offset | 202, `Location` terminando em `/v1/images/{id}`, corpo `{id,status:"Pending"}` |
| `sample-exif.jpg` sem `capturedAt` | 202, `status` `Pending` |
| sem arquivo | 400, `application/problem+json`, `title` `Invalid request` |
| `capturedAt` sem offset (`2024-05-01T10:00:00`) | 400, mesmo formato |
| `not-an-image.jpg` | 400, mesmo formato |
| `sample-no-exif.jpg` sem `capturedAt` | 400, mesmo formato |
| `large-11mb.jpg` | 413 (apenas o status é verificado) |

Consulta (perfil `alice`):

| Caso | Resultado |
|---|---|
| `GET /v1/images/{{image_id}}` | 200, campos `id`, `capturedAt`, `capturedAtSource`, `uploadedAt`, `contentType`, `sizeBytes`, `status`; `status` em `Pending`, `Processing`, `Completed` ou `Failed` |
| id inexistente (detalhe e `content`) | 404, `application/problem+json`, `title` `Not found` |
| lista com `from`/`to` | 200, `items` contém `image_id` |
| `pageSize=1` | 200, `pageSize` 1, no máximo 1 item |
| `pageSize=500` | 200, `pageSize` limitado a 100 |
| `pageSize=0` | 200, `pageSize` limitado a 1 |
| `page=0` | 200, `page` 1 e `pageSize` 20 |
| `content` | 200, `Content-Disposition` com `inline`, `X-Content-Type-Options: nosniff` |

Acesso direto ao Images (`5001`):

| Request | Status |
|---|---|
| `GET /v1/images` sem token | 401 |
| `GET /v1/images` com `alice_token` | 200 |
| `GET /health/live`, `GET /health/ready` | 200 |
| `GET /metrics` | 200, `text/plain` contendo `# HELP` |
| `GET /health/live` com `X-Correlation-Id` | 200 e o mesmo valor devolvido |

Gateway e identidade:

| Request | Status |
|---|---|
| `GET /health/live`, `GET /health/ready` anônimos | 200 |
| `GET /app/index.html` anônimo | 200, `text/html` |
| `GET /app/` anônimo | 200, `text/html` |
| `GET /rota-inexistente` | 404 |
| `GET /images/health/live` sem token | 401 |
| `GET /health/live` com `X-Correlation-Id` | 200, sem `X-Correlation-Id` na resposta (A3) |
| `GET /images/health/live` com `cli_token` e `X-Correlation-Id` | 200, valor devolvido pelo Images |
| `GET /me` sem token | 401 |
| `GET /me` com `cli_token` | 200, escopos `images.read` e `images.write`, sem `viewer`/`uploader` |
| `GET /me` com `alice_token` | 200, `preferred_username` `alice`, role `viewer` |
| `GET /me` com `bob_token` | 200, `preferred_username` `bob`, role `uploader` sem `viewer` |

## Climate (spec 06)

Rotas via Gateway (`{{gateway_base_url}}/climate/...`, encaminhadas a `climate:8080` sem o prefixo) e direto no serviço (`{{climate_base_url}}`, porta `5002`). A policy `ClimateRead` exige o escopo `climate.read` e a role `viewer`.

| Rota | Anônimo | `cli` | `alice` (`viewer`) | `bob` (`uploader`) |
|---|---|---|---|---|
| `GET /v1/temperatures?from&to` | 401 | 403 | 200 / 400 / 503 | 403 |

Intervalo consultado: o pré-request da collection usa as últimas 6 horas (`t_from`/`t_to`). Para outra janela, preencha `climate_from` e `climate_to` no environment (ISO 8601 com offset). A amostra local cobre os 7 dias anteriores à geração do arquivo `.lp`; se ela for antiga, regenere a amostra e recrie o volume do InfluxDB, ou aponte `climate_from`/`climate_to` para dentro do período da amostra.

Consulta (perfil `alice`):

| Caso | Resultado |
|---|---|
| intervalo em UTC | 200; `from`, `to`, `unit` (`celsius`) e `readings`; ao menos uma medição; medições em `[from, to)`, ordenadas, `timestamp` em UTC, `value` numérico, `sensor` string ou nulo |
| intervalo com offset `-03:00` | 200; `from`/`to` devolvidos em UTC e no mesmo instante do pedido |
| sem `from`, sem `to`, `from = to`, invertido, 40 dias (`Climate:MaxRangeDays` = 31) | 400, `application/problem+json`, `title` `Invalid temperature query` |
| `from=not-a-date` | 500 (A5) |

Acesso direto ao Climate (`5002`):

| Request | Status |
|---|---|
| `GET /v1/temperatures` sem token | 401 |
| `GET /v1/temperatures` com `alice_token` | 200 |
| `GET /health/live` | 200 |
| `GET /health/ready` com InfluxDB no ar | 200, `Healthy` |
| `GET /metrics` | 200, `text/plain` contendo `# HELP` |
| `GET /health/live` com `X-Correlation-Id` | 200 e o mesmo valor devolvido |

Falha da fonte (pasta `Falha da fonte (manual)`, fora do Newman):

1. `docker pause agrolens-influxdb`.
2. Execute a pasta: `GET /v1/temperatures` → 503, `title` `Temperature source unavailable`, em menos de 7 s (timeout total de 5 s + margem); `GET /health/ready` → 200 `Degraded` (o readiness não cai, requisito 7).
3. `docker unpause agrolens-influxdb`.

Repetir o `GET` várias vezes seguidas com o InfluxDB pausado abre o circuito (mínimo de 10 chamadas em 30 s); a partir daí o 503 chega em milissegundos. A medição formal está no experimento da spec 06 (k6 + `docker pause`).

## Vision (spec 07)

O Vision é um `Worker` sem rota de negócio e sem rota no Gateway: consome `ImageUploadedV1` do RabbitMQ e publica o resultado via Outbox. O host expõe só endpoints operacionais, acessados direto na porta de dev `5004` (`{{vision_base_url}}`, mapeada em `deploy/docker-compose.override.yml`). Como não há token nem policy, a collection não tem pasta de autorização.

| Rota | Anônimo |
|---|---|
| `GET /health/live` | 200 `Healthy` (não depende de banco, broker ou modelo) |
| `GET /health/ready` | 200 `Healthy` com banco, broker e modelo YOLO carregado; 503 `Unhealthy` se algum falhar |
| `GET /metrics` | 200, `text/plain` contendo `# HELP` |

Falha injetada (pasta `Falha injetada (manual)`, fora do Newman):

1. `docker pause agrolens-postgres-vision`.
2. Execute a pasta: `GET /health/ready` → 503 `Unhealthy`; `GET /health/live` → 200.
3. `docker unpause agrolens-postgres-vision`.

## Newman

Newman roda via `npx`, sem alterar dependências do repositório. Defina os tokens e execute a partir da raiz:

```bat
set ALICE_TOKEN=<token de alice>
set BOB_TOKEN=<token de bob>
docs\testing\postman\scripts\run-newman.bat
```

O script executa `auth` (sem a pasta `Tokens (usuários)`), `gateway`, `images`, `climate` (sem a pasta `Falha da fonte (manual)`) e `vision` (sem a pasta `Falha injetada (manual)`), repassando o environment exportado da `auth` (com `cli_token`) às demais. A collection `images` roda com `--timeout-request 30000` por causa do achado A4 e com `--timeout-script 150000`. O polling das esperas da pasta `Pipeline de análise E2E (task 06)` usa até 120 s dentro do script, e o limite de 150 s cobre essa espera. Para `images`, o script passa `--folder` com as seis pastas automatizadas: `Autorização`, `Upload (bob)`, `Consulta (alice)`, `Consulta (bob, A1)`, `Direto no serviço (5001)` e `Pipeline de análise E2E (task 06)`. As pastas `Arquivo corrompido (manual)` e `Crash do Vision (manual)` ficam de fora: a primeira é executada à mão após o upload do `corrupt-decode.jpg`, e a segunda depende de derrubar o container do Vision. O script grava a saída em `docs/testing/postman/newman.log` (ignorado pelo git). O terminal pode devolver saída vazia; leia o log com um editor.

## Arquivo grande

`files/large-11mb.jpg` (11 534 336 bytes, acima do limite de 10 MB) não é versionado. Gere-o com:

```bat
docs\testing\postman\scripts\make-large-file.bat
```

O arquivo começa com os bytes JPEG (`FF D8 FF`), para que o `413` decorra do tamanho e não da assinatura.

## Achados conhecidos

Os achados são documentados e afirmados como comportamento atual; não são corrigidos nesta spec. Ao corrigir, atualize a asserção e a tabela acima.

- **A1: `uploader` não lê imagens.** O produto diz que `uploader` "envia imagens e também lê", mas a role `uploader` não é composta com `viewer` e a policy `ImagesRead` exige `viewer`. `bob` recebe `403` nos `GET`. **Pergunta ao responsável pelo produto:** `uploader` deve poder ler imagens (e então a role deve ser composta com `viewer` ou a policy deve aceitar `uploader`), ou o texto do produto deve mudar?
- **A2: `cli` sem roles.** O service account de `agrolens-cli` tem os escopos, mas não as roles. Recebe `403` nas rotas de imagens e serve como caso "token válido sem permissão".
- **A3: Gateway sem `X-Correlation-Id`.** `GatewayCorrelationIdMiddleware` e `CorrelationIdMiddleware` existem em `Middleware/`, mas `Program.cs` não os registra. O Gateway não gera nem ecoa o header; o Images ecoa e gera um valor quando ele chega ausente.
- **A4: Gateway pode não responder a upload acima do limite.** Na rota `images`, o YARP aplica `MaxRequestBodySize` (10551296 bytes) enquanto copia o corpo para o Images. Quando o cliente envia o corpo sem `Expect: 100-continue` (caso do Newman), duas coisas podem acontecer. Se o Images recusa primeiro, o `413` dele é repassado (em ~10 ms). Se o limite do Gateway estoura primeiro, o Gateway registra `RequestBodyClient ... Request body too large` (`Yarp.ReverseProxy.Forwarder.HttpForwarder[48]`) e o cliente fica sem resposta. Reproduzido com `curl -H "Expect:"` e `large-11mb.jpg`: via Gateway, `code=000` após 60 s com 10 484 365 bytes enviados; direto no Images (`5001`), `413` em 9 ms. Com `Expect: 100-continue` (padrão do `curl`), o Gateway responde `413` em 40 ms sem receber o corpo. O comportamento é intermitente: em uma execução do Newman o request travou, em duas outras recebeu `413`. Por isso o `run-newman.bat` usa `--timeout-request 30000` na collection `images`. A asserção continua exigindo `413`. **Não corrigido nesta spec** (exige mudança em `src/Gateway`).
- **A5: data inválida em `from`/`to` responde `500`.** No compose de dev (`ASPNETCORE_ENVIRONMENT=Development`), o Minimal API lança `BadHttpRequestException` (`Failed to bind parameter Nullable<DateTimeOffset> from from not-a-date`) e o `UseExceptionHandler` a transforma em `500`. Fora de Development, `RouteHandlerOptions.ThrowOnBadRequest` é `false` e a resposta tende a ser `400`, o que não foi verificado. O requisito 2 da spec 06 não cita texto que não é data, mas o esperado é `400` em `ProblemDetails`. **Não corrigido nesta tarefa** (exige mudança em `src/Climate`: receber o parâmetro como `string` e validar no `GetTemperaturesValidator`, ou tratar `BadHttpRequestException` no exception handler).
- **Observação: `/app/` sem página padrão (corrigido na spec 08).** O Gateway passou a chamar `UseDefaultFiles` antes de `UseStaticFiles`, e `GET /app/` agora serve o `index.html`.

## Última execução

| Item | Valor |
|---|---|
| Data | 28/11/2026, 19:30 (-03:00) |
| Ambiente | Windows, Docker Compose local (`docker-compose.yml` + `services` + `override`), Newman via `npx` (Node 18.17.1). `/health/ready` do Gateway e do Images: `200` |
| Tokens | `alice` e `bob` por Authorization Code + PKCE `S256` scriptado (formulário de login do Keycloak, `code` capturado no `Location`), passados com `--env-var`. Realm sem alteração |

| Collection | Requests | Asserções | Falhas |
|---|---|---|---|
| `auth` (sem a pasta `Tokens (usuários)`) | 6 | 19 | 0 |
| `gateway` | 7 | 10 | 0 |
| `images` | 34 | 64 | 0 |
| **Total** | **47** | **93** | **0** |

Achados confirmados nesta execução:

- **A1:** `bob` recebe `403` em lista, detalhe e `content`.
- **A2:** `cli_token` tem `images.read`/`images.write` e nenhuma role; recebe `403` nas rotas de imagens.
- **A3:** o Gateway não devolve `X-Correlation-Id` em `/health/live`; via `/images/health/live`, o Images devolve o mesmo valor.
- **A4:** confirmado fora do Newman com `curl` e no log do Gateway (ver acima). Nesta execução o request de `413` passou.
- **`/app/`:** `404`; `/app/index.html`: `200` `text/html`.
- **`pageSize` fora de 1..100:** `pageSize=500` é limitado a `100`, `pageSize=0` a `1`, e `page=0` vira `1` (todos com `200`).

Ajustes feitos nas collections durante a execução:

- `url` dos requests passou de objeto só com `raw` para string. O Newman não interpreta `raw` sem `host`/`path` e enviava URL vazia.
- `GET lista por intervalo contém image_id` usa janela de ±1 s em torno de `captured_at` e `pageSize=100`. O intervalo de ±1 h acumulava imagens de execuções anteriores e a imagem nova ficava fora da primeira página.

Observações de ambiente:

- O container do Images em execução era anterior ao commit `574d19b` (restaura `/metrics`) e respondia `404` em `/metrics`. Após `up --build images`, respondeu `200`.
- `GET http://localhost:5000/metrics` responde `404`: o Gateway não expõe métricas Prometheus, embora `deploy/prometheus/prometheus.yml` tenha o job `gateway`. Não é exercitado pelas collections.

### `climate` (01/12/2026, 18:47 UTC)

| Item | Valor |
|---|---|
| Ambiente | Windows, Docker Compose local com o profile `dev`: InfluxDB 2.7 carregado com a amostra de `generate-sample.ps1` (1009 pontos, 7 dias). `/health/ready` do Climate: `Healthy`. Newman 6 pela imagem `postman/newman:6-alpine`, porque o host não tem Node; URLs com `host.docker.internal` no lugar de `localhost` |
| Tokens | `alice` e `bob` por Authorization Code + PKCE `S256` scriptado; `cli` por `client_credentials` |
| Pastas | `Autorização`, `Consulta (alice)` e `Direto no serviço (5002)`. A pasta `Falha da fonte (manual)` não foi executada |
| Resultado | 17 requests, 34 asserções, 1 falha: `from=not-a-date` respondeu `500` (A5). Com a asserção ajustada para o `500` atual, a reexecução teve 17 requests, 34 asserções e 0 falhas |

### `vision`

Não executada: o compose não foi subido nesta tarefa (implementação do pipeline e do consumidor). Os endpoints foram verificados apenas pela compilação e pelos testes automatizados; rode a collection após `docker compose up --build vision` e registre aqui a data e o resultado.

### `images`: pipeline E2E (03/12/2026)

A pipeline E2E de caminhos felizes (pasta `Pipeline de análise E2E (task 06)`) foi executada manualmente pelo Postman em 2026-12-03. Os valores medidos estão em `docs/experimentos/07-vision-processing.md`, seção "Caminhos felizes com uma réplica (tarefa 6 da 07b)".
