# Requirements Document

> **Spec 05a: Collections Postman das rotas existentes.** Pré-requisito: spec `05-images-ingestion` (rotas do Images) e Gateway com autenticação (spec `04`). Esta spec não altera código de produção nem o realm.

## Introduction
O diretório `docs/testing/postman/` guarda collections da época do serviço Catalog (`catalog.postman_collection.json`, `gateway.postman_collection.json` apontando para `/catalog/v1/products`) e um environment com variáveis obsoletas (`catalog_base_url`, escopos de catalog/inventory). Nenhuma rota atual está coberta. Esta spec substitui esse material por três collections (`auth`, `gateway`, `images`), um environment atualizado, arquivos de amostra para upload e um `README.md` que documenta a execução e os resultados esperados.

## Conceito de SD exercitado
- **Tópico da disciplina:** segurança distribuída (validação de JWT em profundidade, no Gateway e no serviço), cliente-servidor via Gateway e propagação de `X-Correlation-Id`.
- **Evidência:** execução das collections pelo Collection Runner do Postman (ou Newman, sem adicioná-lo como dependência do repositório), com o resultado registrado em `docs/testing/postman/README.md`.

## Glossary
- **Gateway**: serviço YARP em `http://localhost:5000`.
- **Images**: serviço de imagens, acessível direto em `http://localhost:5001` e via Gateway em `/images/...`.
- **Keycloak**: provedor OIDC em `http://localhost:8180`, realm `agrolens`.
- **Perfil**: identidade de teste. `cli` (service account de `agrolens-cli`, sem roles), `alice` (`viewer`), `bob` (`uploader`) e anônimo (sem token).
- **Collections**: os arquivos `auth`, `gateway` e `images` em `docs/testing/postman/`.
- **Environment**: arquivo `AgroLens.postman_environment.json`.

## Requirements
1. O ENVIRONMENT DEVE definir `gateway_base_url`, `images_base_url`, `keycloak_base_url`, `keycloak_realm`, os client ids, `callback_url` (`http://localhost:5000/app/postman-callback`), `cli_token`, `alice_token`, `bob_token`, `image_id`, `from` e `to`, e DEVE omitir variáveis de `catalog`/`inventory` e qualquer segredo além do secret de dev já versionado no realm.
2. QUANDO a collection `auth` for executada, ELA DEVE cobrir: discovery OIDC; token `client_credentials` salvo em `cli_token` com conferência de `iss`, `aud` e escopos; `GET /me` sem token (`401`); `GET /me` com cada perfil (`200`) e conferência de `roles` no JWT.
3. O SISTEMA DE TESTE DEVE obter os tokens de `alice` e `bob` por OAuth 2.0 Authorization Code com PKCE S256 configurado na pasta `Tokens (usuários)` da collection `auth`, com um passo que copia o token para `alice_token`/`bob_token`, e o `README.md` DEVE descrever o procedimento passo a passo.
4. QUANDO a collection `gateway` for executada, ELA DEVE verificar `GET /health/live` e `GET /health/ready` anônimos (`200`), `GET /app/` anônimo (`200`), rota inexistente (`404`) e o envio de `X-Correlation-Id`, registrando se a resposta o ecoa.
5. A collection `images` DEVE cobrir, via Gateway, a matriz de autorização das quatro rotas de imagens para os perfis anônimo (`401`), `cli` (`403`), `alice` e `bob` conforme as policies `ImagesRead` (escopo `images.read` e role `viewer`) e `ImagesWrite` (escopo `images.write` e role `uploader`).
6. A collection `images` DEVE cobrir a validação: upload JPEG com `capturedAt` (`202`, `Location`, corpo `{id,status}`), `400` sem arquivo, `400` com `capturedAt` sem offset, `400` com `.txt` renomeado para `.jpg`, `400` sem `capturedAt` e sem EXIF, `413` acima de 10 MB, `404` para `id` inexistente, paginação (`page`, `pageSize` limitado a 1..100, corpo `{items,page,pageSize,totalCount}`), e `GET /v1/images/{id}/content` com `Content-Disposition` `inline` e `X-Content-Type-Options: nosniff`; o `id` criado DEVE ser encadeado em `image_id`.
7. A collection `images` DEVE conter a pasta `Direto no serviço (5001)` com: sem token `401`, `GET /health/live`, `GET /health/ready` e `GET /metrics`, para demonstrar defesa em profundidade.
8. O DIRETÓRIO `docs/testing/postman/files/` DEVE conter um JPEG pequeno (com EXIF `DateTimeOriginal`), um JPEG pequeno sem EXIF, um PNG pequeno e um `.txt` renomeado para `.jpg`; o arquivo maior que 10 MB DEVE ser gerado por script, listado no `.gitignore` e descrito no `README.md`.
9. QUANDO a spec for concluída, OS ARQUIVOS `catalog.postman_collection.json` e o conteúdo obsoleto de `gateway.postman_collection.json` DEVEM ter sido removidos ou substituídos, e as referências em `deploy/COMANDOS.md` e demais documentos DEVEM apontar para as collections novas.
10. O `README.md` DEVE conter pré-requisitos (compose no ar), importação, ordem de execução, obtenção dos tokens de `alice` e `bob`, a tabela rota × perfil × status esperado, execução com Newman (via `npx`, sem alterar dependências do repositório), o resultado da última execução e os achados conhecidos.
11. AS COLLECTIONS DEVEM afirmar o comportamento atual dos achados conhecidos: `bob` (`uploader`) recebe `403` em `GET /v1/images*` e o Gateway não ecoa `X-Correlation-Id` (o Images ecoa).

## Achados a registrar (sem correção nesta spec)
- **A1 — `uploader` não lê imagens:** o produto diz que `uploader` "envia imagens e também lê", mas a role `uploader` não é composta com `viewer` e `ImagesRead` exige `viewer`. `bob` recebe `403` nos `GET`. A divergência será registrada no `README.md` e levada ao responsável pelo produto como pergunta.
- **A2 — `cli` sem roles:** o service account de `agrolens-cli` tem os escopos, mas não as roles; recebe `403` nas rotas de imagens e serve como caso "token válido sem permissão".
- **A3 — Gateway sem correlation id:** `GatewayCorrelationIdMiddleware` e `CorrelationIdMiddleware` existem em `Middleware/`, mas `Program.cs` não os registra; o Gateway não gera nem ecoa `X-Correlation-Id`, e o Images gera um valor quando ele chega ausente.

## Critérios de aceite
- [ ] Os três arquivos `*.postman_collection.json` e o environment são JSON válido e importam sem erro no Postman.
- [ ] Nenhum arquivo em `docs/testing/postman/` cita `catalog`, `inventory` ou `/catalog/v1/products`.
- [ ] Execução completa (Runner ou Newman) contra o compose no ar: 0 asserções com falha.
- [ ] `README.md` contém a tabela rota × perfil × status, o procedimento de tokens e os achados A1 a A3.
- [ ] `deploy/COMANDOS.md` aponta para as collections novas.

## Evidência / experimento
- **Hipótese:** as policies são aplicadas no Gateway e no serviço, e o resultado de cada combinação rota × perfil é o da tabela do `README.md`.
- **Procedimento:** subir o compose, obter os tokens, executar as collections `auth`, `gateway` e `images` nessa ordem.
- **Métrica de sucesso:** 0 asserções com falha e todos os status da tabela confirmados.
- **Relatório:** seção "Última execução" em `docs/testing/postman/README.md`.

## Fora de escopo
- Alterar código de produção, realm do Keycloak ou policies (os achados A1 a A3 só são documentados).
- Rotas ainda inexistentes (`Climate`, `Vision`, `Monitoring`, `Alerts`).
- Integração das collections ao CI e testes de carga (k6).
