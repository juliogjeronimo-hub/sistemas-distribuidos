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

O script executa `auth` (sem a pasta `Tokens (usuários)`), `gateway` e `images`, repassando o environment exportado da `auth` (com `cli_token`) às demais, e grava a saída em `docs/testing/postman/newman.log` (ignorado pelo git). O terminal pode devolver saída vazia; leia o log com um editor.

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
- **Observação: `/app/` sem página padrão.** O Gateway usa `UseStaticFiles` sem `UseDefaultFiles` (inferido do código). Por isso a collection testa `/app/index.html` e não `/app/`.

## Última execução

_Ainda não executada._
