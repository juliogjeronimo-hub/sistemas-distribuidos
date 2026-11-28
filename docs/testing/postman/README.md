# Collections Postman do AgroLens

Collections que exercitam segurança distribuída (JWT validado no Gateway e no serviço), cliente-servidor via Gateway e propagação de `X-Correlation-Id`. A evidência é a execução das collections, registrada em "Última execução".

| Arquivo | Conteúdo |
|---|---|
| `AgroLens.postman_environment.json` | Environment "AgroLens" com URLs, clients e variáveis de token |
| `auth.postman_collection.json` | Discovery OIDC, `client_credentials`, `GET /me` por perfil, pasta `Tokens (usuários)` (PKCE) |
| `gateway.postman_collection.json` | Health, `/app/index.html`, rota inexistente, `X-Correlation-Id` |
| `images.postman_collection.json` | Matriz de autorização, upload, validação, consulta e acesso direto (`5001`) |
| `files/` | Arquivos de amostra para upload (`large-11mb.jpg` é gerado por script) |
| `scripts/` | `make-large-file.bat` e `run-newman.bat` |

## Pré-requisitos

- Compose no ar (infra, serviços e Keycloak) e `GET http://localhost:5000/health/ready` e `GET http://localhost:5001/health/ready` respondendo `200`. Subida: `deploy/run-compose.ps1` ou ver `deploy/COMANDOS.md`.
- Postman Desktop (o fluxo PKCE usa o navegador embutido) ou Node.js para o Newman.
- Usuários de desenvolvimento do realm: `alice` (`viewer`) e `bob` (`uploader`).

## Importação

1. Importe o environment e as três collections.
2. Selecione o environment "AgroLens".
3. Em Settings → **Working directory**, aponte para `docs/testing/postman` do repositório. Sem isso, os uploads com `files/<nome>` falham.
4. Gere o arquivo grande (ver "Arquivo grande").

## Ordem de execução

1. `auth`: grava `cli_token`, `alice_token` e `bob_token`.
2. `gateway`: usa `cli_token` no request 7.
3. `images`: usa os três tokens; o upload grava `image_id`, `captured_at`, `from` e `to`, usados pelas consultas seguintes.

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
| `GET /rota-inexistente` | 404 |
| `GET /images/health/live` sem token | 401 |
| `GET /health/live` com `X-Correlation-Id` | 200, sem `X-Correlation-Id` na resposta (A3) |
| `GET /images/health/live` com `cli_token` e `X-Correlation-Id` | 200, valor devolvido pelo Images |
| `GET /me` sem token | 401 |
| `GET /me` com `cli_token` | 200, escopos `images.read` e `images.write`, sem `viewer`/`uploader` |
| `GET /me` com `alice_token` | 200, `preferred_username` `alice`, role `viewer` |
| `GET /me` com `bob_token` | 200, `preferred_username` `bob`, role `uploader` sem `viewer` |

## Newman

Newman roda via `npx`, sem alterar dependências do repositório. Defina os tokens e execute a partir da raiz:

```bat
set ALICE_TOKEN=<token de alice>
set BOB_TOKEN=<token de bob>
docs\testing\postman\scripts\run-newman.bat
```

O script executa `auth` (sem a pasta `Tokens (usuários)`), `gateway` e `images`, repassando o environment exportado da `auth` (com `cli_token`) às demais. A collection `images` roda com `--timeout-request 30000` por causa do achado A4. O script grava a saída em `docs/testing/postman/newman.log` (ignorado pelo git). O terminal pode devolver saída vazia; leia o log com um editor.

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
- **Observação: `/app/` sem página padrão.** O Gateway usa `UseStaticFiles` sem `UseDefaultFiles`. `GET /app/` e `GET /app` respondem `404`, confirmado na execução de 28/11/2026. Por isso a collection testa `/app/index.html`.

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
