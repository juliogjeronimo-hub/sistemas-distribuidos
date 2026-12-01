# Design Document: Collections Postman das rotas existentes

## Overview
Três collections Postman v2.1 (`auth`, `gateway`, `images`) compartilham um environment. Os tokens são obtidos na `auth` e reutilizados nas demais por variáveis. Cada request tem scripts `pm.test` que afirmam status e, quando relevante, corpo e headers. Nada é adicionado como dependência do repositório; Newman roda via `npx`.

## Architecture

Postman (Runner ou Newman) chama o Gateway (`5000`), o Keycloak (`8180`) e o Images direto (`5001`). Os tokens fluem do Keycloak para variáveis do environment e daí para o header `Authorization` de cada request.

### Decisões
- **Três collections, não uma:** separa o que testa identidade (`auth`), borda (`gateway`) e serviço (`images`), na ordem em que dependem entre si.
- **Tokens por variável de environment** (`cli_token`, `alice_token`, `bob_token`), não por auth herdada: a matriz de autorização precisa trocar de perfil a cada request, e cada request define o header `Authorization: Bearer {{...}}` explicitamente (ou nenhum, para o anônimo).
- **Alice e bob por Authorization Code + PKCE:** o client `agrolens-web` tem `directAccessGrants` desligado e o realm não será alterado. A pasta `Tokens (usuários)` usa a auth OAuth 2.0 do Postman (Authorization Code with PKCE, `S256`, `callback_url` = `http://localhost:5000/app/postman-callback`, que casa com o redirect `http://localhost:5000/app/*`). O navegador embutido do Postman intercepta o redirect. Um request final da pasta lê o token e grava `alice_token`/`bob_token` (um par de requests por usuário, porque a sessão do Keycloak é por login). No Newman a pasta é ignorada e os tokens entram por `--env-var`.
- **Comportamento atual como fonte de verdade:** os achados A1 a A3 são afirmados como estão. Quando o código for corrigido, a asserção muda junto com a correção.
- **Upload por caminho relativo:** requests `form-data` com tipo `file` referenciam `files/<nome>`. O Postman exige que o arquivo esteja no diretório de trabalho; o `README.md` indica como configurá-lo (Settings → Working directory = `docs/testing/postman`). No Newman usa-se `--working-dir docs/testing/postman`.
- **Sem segredos novos:** o `client_secret` de `agrolens-cli` já está versionado no realm e no environment (`agrolens-cli-dev-secret`).

## Components and Interfaces

### Arquivos
```
docs/testing/postman/
  AgroLens.postman_environment.json     # atualizado
  auth.postman_collection.json          # novo
  gateway.postman_collection.json       # substituído
  images.postman_collection.json        # novo
  catalog.postman_collection.json       # removido
  README.md                             # novo
  files/
    sample-exif.jpg   sample-no-exif.jpg   sample.png   not-an-image.jpg
    .gitkeep-large                      # nota; o arquivo large-11mb.jpg é gerado e ignorado
  scripts/
    make-large-file.bat                 # gera files/large-11mb.jpg (11 MB)
    run-newman.bat                      # roda as collections e grava newman.log
```
`.gitignore` recebe `docs/testing/postman/files/large-11mb.jpg` e `docs/testing/postman/*.log`.

## Data Models

### Environment
| Variável | Valor inicial | Observação |
|---|---|---|
| `gateway_base_url` | `http://localhost:5000` | |
| `images_base_url` | `http://localhost:5001` | acesso direto |
| `keycloak_base_url` | `http://localhost:8180` | |
| `keycloak_realm` | `agrolens` | |
| `cli_client_id` / `cli_client_secret` | `agrolens-cli` / `agrolens-cli-dev-secret` | secret de dev |
| `web_client_id` | `agrolens-web` | client público |
| `callback_url` | `http://localhost:5000/app/postman-callback` | |
| `cli_token`, `alice_token`, `bob_token` | vazio | tipo `secret` |
| `image_id` | vazio | gravado pelo upload `202` |
| `from` / `to` | vazio | gravados no pré-request do upload (`capturedAt` ± 1 h) |
| `captured_at` | vazio | ISO 8601 com offset, gerado no pré-request |

### Collection `auth`
| # | Request | Afirmações |
|---|---|---|
| 1 | `GET {{keycloak_base_url}}/realms/{{keycloak_realm}}/.well-known/openid-configuration` | `200`; `issuer` termina em `/realms/agrolens`; `token_endpoint` presente |
| 2 | `POST .../protocol/openid-connect/token` (`client_credentials`) | `200`; salva `cli_token`; JWT com `iss` do realm, `aud` contendo `agrolens-api`, `scope` com `images.read` e `images.write`; `roles` sem `viewer`/`uploader` |
| 3 | `GET {{gateway_base_url}}/me` sem token | `401` |
| 4 | `GET /me` com `cli_token` | `200`; `scopes` contém os escopos; `roles` sem perfis de usuário |
| 5 | Pasta `Tokens (usuários)`: autorização PKCE + cópia para `alice_token` / `bob_token` | token presente; `exp` no futuro |
| 6 | `GET /me` com `alice_token` | `200`; `preferred_username = alice`; `roles` contém `viewer` |
| 7 | `GET /me` com `bob_token` | `200`; `preferred_username = bob`; `roles` contém `uploader` e não contém `viewer` |

Os scripts decodificam o JWT com `atob` sobre o segmento do payload (base64url normalizado), sem biblioteca extra.

### Collection `gateway`
`GET /health/live` e `/health/ready` → `200` anônimo; `GET /app/` → `200` `text/html`; `GET /rota-inexistente` → `404`; `GET /health/live` com `X-Correlation-Id: pm-{{$guid}}` → `200` e a asserção do header de resposta registra o comportamento atual (A3, sem eco). Há um segundo request para `/images/health/live` com o mesmo header: espera-se eco, porque o Images o devolve.

### Collection `images` (via Gateway)
Todos os caminhos usam `{{gateway_base_url}}/images/...`, que o YARP encaminha a `images:8080` sem o prefixo `/images`.

Matriz de autorização (`H` = `Authorization` ausente):

| Rota | Anônimo | `cli` | `alice` (`viewer`) | `bob` (`uploader`) |
|---|---|---|---|---|
| `POST /v1/images` | 401 | 403 | 403 | 202 |
| `GET /v1/images` | 401 | 403 | 200 | 403 (A1) |
| `GET /v1/images/{id}` | 401 | 403 | 200 | 403 (A1) |
| `GET /v1/images/{id}/content` | 401 | 403 | 200 | 403 (A1) |

Validação e fluxo (ordem de execução):
1. Pasta `Autorização`: anônimo, `cli` e `alice` no `POST`; anônimo e `cli` nos `GET` (usa `image_id` de exemplo, `00000000-0000-0000-0000-000000000001`, pois a policy responde antes de consultar).
2. Pasta `Upload (bob)`: JPEG com `capturedAt` → `202`, `Location` termina em `/v1/images/{id}`, corpo `{id,status:"Pending"}`, grava `image_id`; JPEG com EXIF e sem `capturedAt` → `202`; `400` sem arquivo; `400` com `capturedAt` sem offset; `400` com `not-an-image.jpg`; `400` com `sample-no-exif.jpg` sem `capturedAt`; `413` com `large-11mb.jpg`.
3. Pasta `Consulta (alice)`: `GET /v1/images/{{image_id}}` → `200` com os campos de `ImageResponse` e `status` em `Pending|Processing|Completed|Failed`; id inexistente → `404` com `application/problem+json`; lista com `from`/`to` contém `image_id`; `pageSize=1` → `items.length ≤ 1`; `pageSize=1000` e `pageSize=0` → afirma o comportamento atual (clamp para 1..100 ou `400`, definido na primeira execução e registrado); `content` → `200`, `Content-Disposition` com `inline`, `X-Content-Type-Options: nosniff`.
4. Pasta `Consulta (bob, A1)`: `GET` de lista, detalhe e `content` → `403`.
5. Pasta `Direto no serviço (5001)`: `GET /v1/images` sem token → `401`; com `alice_token` → `200`; `GET /health/live` e `/health/ready` → `200`; `GET /metrics` → `200` com `text/plain` contendo `# HELP`; `GET /health/live` com `X-Correlation-Id` → eco do mesmo valor.

O limite de 413 depende do `MaxRequestBodySize` do Gateway (10551296 bytes ≈ 10,06 MiB) e de `Images:MaxFileSizeBytes`: o arquivo de 11 MB excede ambos. Se o Gateway recusar antes do Images, o corpo do `413` pode não ser `ProblemDetails`; a asserção confere apenas o status.

### Scripts auxiliares
- `scripts/make-large-file.bat`: gera `files/large-11mb.jpg` com `fsutil file createnew` e grava os primeiros bytes JPEG (`FF D8 FF`) via `powershell -Command` dentro do `.bat`, para que o 413 seja decidido pelo tamanho, não pela assinatura.
- `scripts/run-newman.bat`: executa `npx --yes newman run` para `gateway`, `auth` (sem a pasta de tokens) e `images`, com `--env-var alice_token=%ALICE_TOKEN%` e `bob_token=%BOB_TOKEN%`, `--working-dir docs/testing/postman` e `--reporters cli,json`; redireciona a saída para `newman.log`. A saída é lida pela ferramenta de leitura de arquivos, pois o terminal pode devolver saída vazia.

## Error Handling
- Token expirado (lifespan curto) → `401` inesperado; o `README.md` orienta repetir o passo de tokens.
- Compose fora do ar → `ECONNREFUSED`; o `README.md` lista o comando de subida e a checagem de `/health/ready`.
- Arquivo de amostra ausente no Runner → request falha; a pasta `Upload` documenta o `Working directory`.

## Testing Strategy
A verificação é por execução das collections (Runner ou Newman) e por checagens de estrutura (JSON válido, contagem de requests, ausência de termos obsoletos).

## Correctness Properties
Não se aplicam testes baseados em propriedades: o artefato é configuração de testes de API (collections), sem função pura com espaço de entrada amplo.
