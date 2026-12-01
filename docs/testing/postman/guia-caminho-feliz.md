# Guia rápido: autenticação e caminho feliz

Ordem mínima para testar as collections em `docs/testing/postman`. Detalhes completos estão no `README.md` da pasta.

## Ideia central

- Toda rota do Gateway (exceto `/health/*`, `/app/*` e rota inexistente) exige token JWT do Keycloak.
- O token vai no header `Authorization: Bearer <token>`.
- Cada collection guarda os tokens e ids em variáveis do environment. Um request usa o que o anterior gravou.
- Por isso: rode na ordem e sem pular.

## Quem é quem

| Usuário | Como obtém token | Perfil | Pode |
|---|---|---|---|
| `cli` | `client_credentials` (automático) | nenhum (só escopos) | Só passa no `/me` e nos health. Recebe `403` em imagens |
| `alice` | Login no navegador (PKCE) | `viewer` | Ler imagens (`GET`) |
| `bob` | Login no navegador (PKCE) | `uploader` | Enviar imagem (`POST`) |

Hoje `bob` **não** consegue ler (`403`). Por isso o fluxo usa `bob` para enviar e `alice` para consultar (achado A1 do README).

## Pré-requisitos

1. Compose no ar. `http://localhost:5000/health/ready` e `http://localhost:5001/health/ready` devem responder `200`.
2. Importar o environment e as 3 collections no Postman.
3. Selecionar o environment "AgroLens".
4. Settings → **Working directory** = `docs/testing/postman` (senão o upload não acha os arquivos).

## Sequência do caminho feliz

### 1. Collection `auth`: obter os tokens

| # | Request | O que faz | Grava |
|---|---|---|---|
| 1 | `1. Discovery OIDC` | Confirma que o Keycloak responde (`200`) | nada |
| 2 | `2. Token client_credentials` | `POST` no Keycloak com `client_id` e `client_secret` do `agrolens-cli` | `cli_token` |
| 3 | `5a. Autorizar alice` | Abre o login no navegador do Postman. Entre como `alice`, clique em **Use Token** e envie | `alice_token` |
| 4 | `5b. Autorizar bob` | Igual, entrando como `bob` (use logout ou janela anônima) | `bob_token` |
| 5 | `6. GET /me com alice_token` | Confere: `alice`, role `viewer` | nada |
| 6 | `7. GET /me com bob_token` | Confere: `bob`, role `uploader` | nada |

Os requests `3` e `4` da collection (`GET /me` sem token → `401`, `GET /me` com `cli_token` → `200`) são checagens extras e podem rodar no meio.

### 2. Collection `gateway` (opcional no caminho feliz)

Só confirma a borda. Precisa de `cli_token`.

- `/health/live` e `/health/ready` anônimos: `200`.
- `/images/health/live` sem token: `401`. Com `cli_token`: `200`.

### 3. Collection `images`: upload e consulta

| # | Pasta / Request | Token | Resultado | Lógica |
|---|---|---|---|---|
| 1 | `Upload (bob)` → `POST JPEG com capturedAt → 202` | `bob_token` | `202`, corpo `{id, status: "Pending"}` | Envia o arquivo `sample-no-exif.jpg` e `capturedAt`. O script calcula `captured_at`, `from` e `to`. O teste grava `image_id` |
| 2 | `Consulta (alice)` → `GET detalhe → 200` | `alice_token` | `200` | Busca a imagem por `{{image_id}}`. `status` pode ser `Pending`, `Processing`, `Completed` ou `Failed` |
| 3 | `Consulta (alice)` → `GET lista por intervalo` | `alice_token` | `200` | Lista por `from`/`to`. A lista deve conter `image_id` |
| 4 | `Consulta (alice)` → `GET content → 200` | `alice_token` | `200` | Baixa o arquivo da imagem (`inline`) |

## Como os requests se encadeiam

```
auth:    cli_token, alice_token, bob_token
            │
images:  bob_token ──POST──► image_id, captured_at, from, to
                                   │
         alice_token ──GET──► usa image_id, from, to
```

- `image_id`, `from`, `to` e `captured_at` só existem depois do `POST` de upload.
- Se rodar a consulta antes do upload, `image_id` está vazio e os `GET` falham.

## Se algo falhar

| Sintoma | Causa provável |
|---|---|
| `401` inesperado | Token expirou (vida curta). Repita a obtenção em `auth` |
| `403` em `GET` com `bob_token` | Esperado hoje (A1). Use `alice_token` |
| `403` com `cli_token` em imagens | Esperado (A2). `cli` não tem perfil |
| Upload falha com arquivo não encontrado | Working directory do Postman não configurado |
| `image_id` vazio | O upload (`202`) não rodou antes da consulta |
