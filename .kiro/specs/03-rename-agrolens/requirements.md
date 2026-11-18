# Requisitos: Renomear OrderHub para AgroLens

> **Pré-requisito:** specs `02a` e `02b` concluídas (estado atual da `main`). Esta spec vem antes de qualquer serviço novo, para que eles já nasçam com o prefixo novo.

## Contexto
O projeto deixa de ser um e-commerce e passa a ser um sistema de monitoramento agrícola (`docs/especificacao-monitoramento-agricola.md`). O nome **OrderHub** descreve pedidos e não serve mais. Nome proposto: **AgroLens** ("Agro" = domínio agrícola; "Lens" = imagens e observação). Alternativas consideradas: `FieldSight`, `CropWatch`.

A troca atinge identificadores técnicos: namespaces `OrderHub.*`, `OrderHub.slnx`, nomes de pastas e projetos, realm `orderhub`, audience `orderhub-api`, clients `orderhub-web` e `orderhub-cli`, nome do projeto Compose e dos containers, dashboard do Grafana, collections do Postman, CI e steering. Esta spec **só renomeia**: o domínio de e-commerce continua até a spec 04.

## Conceito de SD exercitado
- **Tópico da disciplina:** gerenciamento de sistemas distribuídos e segurança. O emissor (`iss`) e o público (`aud`) fazem parte da identidade que cada serviço valida localmente; trocar o realm invalida, de forma observável, todos os tokens emitidos antes.
- **Premissas do modelo de sistema:** serviços validam o JWT sem consultar o Keycloak a cada requisição (chaves em cache); um cliente pode guardar um token antigo.

## Requisitos (EARS)
1. O SISTEMA DEVE usar o prefixo `AgroLens` em namespaces, projetos, pastas, solution (`AgroLens.slnx`) e imagens Docker (`agrolens/<service>:<versão>`).
2. O SISTEMA DEVE usar o realm `agrolens`, a audience `agrolens-api` e os clients `agrolens-web` (Authorization Code + PKCE) e `agrolens-cli` (`client_credentials`), preservando as configurações atuais de cada um (redirect URIs, PKCE S256, tempo de vida de 300 s, mapper `roles`).
3. QUANDO uma API receber um token emitido pelo realm `orderhub`, O SISTEMA DEVE responder `401`.
4. QUANDO o ambiente for iniciado com `docker compose -f docker-compose.yml -f docker-compose.services.yml up`, O SISTEMA DEVE subir com o projeto Compose `agrolens` e todos os containers saudáveis.
5. O SISTEMA DEVE manter o comportamento atual: login PKCE em `/app`, `/me`, CRUD do Catalog e matriz 401/403/200 iguais aos da `main`.
6. O SISTEMA DEVE manter a extensão de autenticação com nome neutro (`AddAgroLensJwtAuth`).
7. SE restar a string `OrderHub`/`orderhub` em arquivo versionado, ENTÃO ela DEVE estar apenas em histórico (specs `01*`/`02*`, relatórios de experimento e ADRs já aceitos) ou na nota de renomeação do README.

## Critérios de aceite
- [ ] `dotnet build AgroLens.slnx -c Release` sem warnings e `dotnet test` com a mesma contagem de testes aprovados da `main`.
- [ ] `docker compose ... config -q` passa; `docker compose ps` mostra containers `agrolens-*` saudáveis.
- [ ] Login de `alice` e `bob` em `http://localhost:5000/app/` funciona; token tem `iss` terminando em `/realms/agrolens` e `aud=agrolens-api`.
- [ ] Token obtido do realm antigo (guardado antes da troca) recebe `401` no Gateway e no Catalog.
- [ ] `git grep -il orderhub -- . ':!.kiro/specs/01*' ':!.kiro/specs/02*' ':!docs/experimentos' ':!docs/adr'` retorna somente o README (nota de renomeação).
- [ ] CI verde com `SOLUTION: AgroLens.slnx`.

## Evidência / experimento
- **Hipótese:** a troca de realm/audience é uma mudança incompatível; tokens antigos são rejeitados por validação local de `iss`/`aud`, sem nenhuma chamada ao Keycloak.
- **Procedimento:** antes da troca, salvar um access token de `alice` com vida estendida (ex.: 1 h, só para o experimento). Aplicar a renomeação e subir o ambiente. Chamar `/me` com o token antigo e com um novo. Registrar o motivo nos logs do JwtBearer (`IDX10205`/`IDX10214`).
- **Métrica de sucesso:** token antigo → `401` com falha de issuer/audience nos logs; token novo → `200`.
- **Relatório:** `docs/experimentos/03-rename-agrolens.md`

## Fora de escopo
- Remover o domínio de e-commerce, mudar roles ou scopes (spec 04).
- Renomear o repositório no GitHub (decisão do dono do repositório; o nome `sistemas-distribuidos` já é neutro).
- Reescrever specs, relatórios e ADRs antigos.
