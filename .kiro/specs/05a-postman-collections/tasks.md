# Implementation Plan: Collections Postman das rotas existentes (05a)

## Overview

**Objetivo:** substituir as collections obsoletas por `auth`, `gateway` e `images`, com environment atualizado, arquivos de amostra e `README.md`, e registrar uma execução completa contra o compose no ar.

**Ambiente:** Windows, comandos via CMD (`cmd /c`). O terminal tem devolvido saída vazia: todo comando deve ser um `.bat` que grava a saída em arquivo de log, lido depois com a ferramenta de leitura. Identificadores técnicos em inglês; textos em português.

---

## Protocolo de execução (ler antes de começar)

1. **Retomada:** leia apenas este arquivo, vá à primeira tarefa `[ ]` e rode a *Checagem*.
2. **Uma tarefa por vez.** Ao concluir, marque `[x]` e faça o commit indicado.
3. **Sem código de produção:** não alterar `src/`, `tests/` nem o realm.
4. **Falhas:** no máximo 2 tentativas por tarefa; persistindo, marque `[!]` e pare.
5. **Resposta final:** no máximo 6 linhas.

Legenda: `[ ]` pendente · `[x]` concluída · `[!]` bloqueada

---

## Tasks

- [x] 1. Atualizar environment e remover collections obsoletas
  - Reescrever `docs/testing/postman/AgroLens.postman_environment.json` conforme a tabela do design (sem `catalog_base_url`, sem escopos de catalog/inventory).
  - Excluir `catalog.postman_collection.json`. Criar `files/` e `scripts/`.
  - Atualizar `.gitignore` com `docs/testing/postman/files/large-11mb.jpg` e `docs/testing/postman/*.log`.
  - *Checagem:* `.bat` que roda `node -e "JSON.parse(require('fs').readFileSync('docs/testing/postman/AgroLens.postman_environment.json'))"` e grava `postman-check.log`; log sem erro. Arquivo `catalog.postman_collection.json` inexistente.
  - _Requisitos: 1, 9_
  - Commit: `docs(infra): atualiza environment do Postman e remove collection do catalog`

- [x] 2. Collection `auth` e arquivos de amostra
  - Criar `auth.postman_collection.json` com os 7 passos do design (pasta `Tokens (usuários)` com auth OAuth 2.0 PKCE S256 e passos de cópia para `alice_token`/`bob_token`).
  - Criar em `files/`: `sample-exif.jpg` (JPEG pequeno com `DateTimeOriginal`), `sample-no-exif.jpg`, `sample.png`, `not-an-image.jpg` (texto puro). Criar `scripts/make-large-file.bat`.
  - *Checagem:* `.bat` valida o JSON da collection e confere os cabeçalhos de bytes dos arquivos (`FF D8 FF` nos dois JPEG, `89 50 4E 47` no PNG) e grava `postman-check.log`; resultado `ok`. `scripts\make-large-file.bat` gera `files/large-11mb.jpg` com 11 534 336 bytes, não rastreado pelo git.
  - _Requisitos: 2, 3, 8_
  - Commit: `docs(auth): adiciona collection auth e arquivos de amostra para upload`

- [x] 3. Collection `gateway`
  - Substituir `gateway.postman_collection.json` pelos requests do design (health, `/app/`, rota inexistente, `X-Correlation-Id` no Gateway e via `/images/health/live`).
  - *Checagem:* `.bat` valida o JSON e confirma que não há `catalog` nem `inventory` no arquivo (`findstr /i` sem resultado), gravando `postman-check.log`.
  - _Requisitos: 4, 9, 11_
  - Commit: `docs(gateway): substitui collection do gateway pelas rotas atuais`

- [x] 4. Collection `images`
  - Criar `images.postman_collection.json` com as pastas `Autorização`, `Upload (bob)`, `Consulta (alice)`, `Consulta (bob, A1)` e `Direto no serviço (5001)`. O pré-request do upload gera `captured_at`, `from` e `to`; o teste do `202` grava `image_id`.
  - Conferir no código (`src/Images/AgroLens.Images.Api`) o tratamento de `pageSize` fora de 1..100 antes de fixar a asserção.
  - *Checagem:* `.bat` valida o JSON, conta os requests (mínimo 25) e confirma que cada request tem ao menos um `pm.test`; resultado em `postman-check.log`.
  - _Requisitos: 5, 6, 7, 11_
  - Commit: `docs(images): adiciona collection images com matriz de autorização e validação`

- [x] 5. README e referências
  - Criar `docs/testing/postman/README.md` com: pré-requisitos, importação, `Working directory`, ordem de execução, obtenção dos tokens de `alice` e `bob`, tabela rota × perfil × status, uso do Newman (`scripts/run-newman.bat`), arquivo grande, achados A1 a A3 (com a pergunta sobre `uploader` ler imagens) e seção "Última execução" vazia.
  - Criar `scripts/run-newman.bat` conforme o design.
  - Atualizar `deploy/COMANDOS.md` (seção "Teste no Postman", linhas ~220 a 228) para as collections novas. Buscar outras referências com `findstr /s /i "catalog.postman_collection" *.md` (log em arquivo) e corrigir as que não sejam histórico de specs.
  - *Checagem:* `.bat` confirma que `README.md` contém `A1`, `A2`, `A3` e `Newman`, e que `deploy/COMANDOS.md` não cita `catalog.postman_collection`; resultado em `postman-check.log`.
  - _Requisitos: 3, 9, 10_
  - Commit: `docs(docs): documenta collections Postman e atualiza referências`

- [x] 6. Executar as collections e registrar o resultado
  - Subir o compose (`deploy/run-compose.ps1` ou `docker compose` via `.bat` com log) e confirmar `/health/ready` do Gateway e do Images.
  - Obter `alice_token` e `bob_token` (Postman ou fluxo PKCE manual) e executar `scripts\run-newman.bat` (ou o Collection Runner); ler `newman.log`.
  - Corrigir asserções erradas das collections (sem mexer em código de produção) e repetir até 0 falhas; registrar a resolução de `pageSize` fora do limite.
  - Preencher "Última execução" do `README.md` (data, ambiente, total de requests e asserções, falhas, achados confirmados) e conferir que `newman.log` não foi versionado.
  - *Checagem:* `newman.log` mostra `failed` = 0 em todas as collections executadas; `README.md` com a seção preenchida.
  - _Requisitos: 2, 4, 5, 6, 7, 10, 11_
  - Commit: `docs(docs): registra execução das collections Postman`

---

## Notes

- Os achados A1 a A3 são documentados, não corrigidos. Quando houver correção, atualizar a asserção e a tabela do `README.md`.
- Newman roda via `npx`, sem alterar dependências do repositório.

## Task Dependency Graph

```json
{
  "waves": [
    { "id": 0, "tasks": ["1"] },
    { "id": 1, "tasks": ["2"] },
    { "id": 2, "tasks": ["3"] },
    { "id": 3, "tasks": ["4"] },
    { "id": 4, "tasks": ["5"] },
    { "id": 5, "tasks": ["6"] }
  ]
}
```
