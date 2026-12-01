# Design: Renomear OrderHub para AgroLens

## Visão geral
Renomeação mecânica, feita em blocos verificáveis: primeiro arquivos e pastas (`git mv`, preserva histórico), depois conteúdo (namespaces e strings), depois identidade (realm), por fim infraestrutura e documentação. A cada bloco o build precisa voltar a passar.

## Decisões (com links para ADRs)
- **Nome:** `AgroLens`. Curto, sem colisão com tipos do .NET, legível em namespaces (`AgroLens.Images.Api`) e em minúsculas (`agrolens`). Se o grupo escolher outro nome, a spec vale com substituição direta do termo.
- **Sem ADR:** é decisão de produto, sem alternativa arquitetural. O registro fica nesta spec e na nota do README.
- **Quebra de compatibilidade assumida:** commits com `!` (`refactor(auth)!: ...`). Não há consumidores externos; não haverá período de convivência entre realms.
- **Histórico preservado:** specs `01*`/`02*`, relatórios de experimento e ADRs aceitos não são reescritos.

## Mapa de renomeação

| Antes | Depois |
|---|---|
| `OrderHub.slnx` | `AgroLens.slnx` |
| `OrderHub.<X>` (namespaces, `.csproj`, pastas, `RootNamespace`, `AssemblyName`) | `AgroLens.<X>` |
| `AddOrderHubJwtAuth` | `AddAgroLensJwtAuth` |
| realm `orderhub`, arquivo `deploy/keycloak/orderhub-realm.json` | realm `agrolens`, `deploy/keycloak/agrolens-realm.json` |
| audience `orderhub-api` (audience mappers e `Auth:Audience`) | `agrolens-api` |
| clients `orderhub-web`, `orderhub-cli` | `agrolens-web`, `agrolens-cli` |
| `Auth:ValidIssuer` `.../realms/orderhub` | `.../realms/agrolens` |
| Compose `name: orderhub`, `container_name: orderhub-*` | `agrolens`, `agrolens-*` |
| Bancos `orderhub_catalog`, usuário `orderhub` | `agrolens_catalog`, `agrolens` (volume recriado em dev) |
| Exchange planejada `orderhub.events` (steering) | `agrolens.events` |
| Dashboard `orderhub-foundation.json` | `agrolens-foundation.json` |
| Postman: collections, environment `OrderHub — Development` | `AgroLens — ...` |
| Imagens `orderhub/<service>` | `agrolens/<service>` |
| Nome de serviço OpenTelemetry (`service.name`) | prefixo `agrolens-` |

## Arquitetura lógica e física
Sem mudança. Mesmos containers, redes e portas (gateway 5000, catalog 5001, keycloak 8180).

## Contratos
### API HTTP/gRPC
Rotas inalteradas. Muda só a identidade do token aceito (`iss`, `aud`).
### Eventos publicados / consumidos
Nenhum evento implementado ainda. Steering passa a citar `agrolens.events`.

## Modelo de dados
Sem mudança de esquema. O banco de dev muda de nome: o volume `postgres-catalog-data` é recriado (`docker compose down -v` só no ambiente local, com confirmação). As migrations não mudam.

## Fluxos e tratamento de falhas
- **Ordem de execução:** pastas/arquivos → conteúdo C# → build → realm → compose → testes → docs.
- **Risco de sessão antiga no navegador:** `sessionStorage` com `state`/`verifier` do realm antigo. O `app.js` já reinicia o login quando o callback falha; documentar "limpar a aba" no relatório.
- **Arquivos não versionados** (`*.log`, `*.ps1` soltos na raiz e em `deploy/`) não são tocados.

## Segurança (escopos e policies)
Roles, scopes e policies inalterados nesta spec. O realm exportado continua sem secrets reais; o secret do `agrolens-cli` segue em User Secrets/variável de ambiente.

## Observabilidade (métricas, logs, traces)
`service.name` e o dashboard do Grafana com o prefixo novo; o job do Prometheus mantém os alvos (`gateway`, `catalog`).

## Testes (unitário, integração, arquitetura, carga, caos)
Nenhum teste novo. Os testes existentes (arquitetura, domínio, integração com Testcontainers, matriz de autorização) são o critério de regressão: mesma contagem de aprovados. Os testes de arquitetura usam nomes de namespace; atualizá-los junto com o código.

## Riscos e alternativas descartadas
- **Substituição cega de texto:** pode quebrar strings de terceiros. Mitigação: substituir por padrões explícitos (`OrderHub.`, `orderhub-`, `orderhub_`, `/realms/orderhub`, `"orderhub"`) e revisar o diff.
- **Manter o nome técnico `OrderHub` e trocar só a marca:** descartado; deixa o código incoerente com o domínio e confunde o agente via steering.
- **Renomear depois do MVP:** descartado; os serviços novos (Images, Climate, Vision, Monitoring) nasceriam com o prefixo antigo e precisariam de uma segunda renomeação.
