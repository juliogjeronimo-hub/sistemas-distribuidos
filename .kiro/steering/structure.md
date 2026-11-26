---
inclusion: always
---
# Estrutura do repositório

```
.kiro/steering/          # regras para o agente
.kiro/specs/             # specs por funcionalidade (requirements, design, tasks)
.github/                 # templates de PR, workflows
docs/                    # documentação em português (adr/, templates/, experimentos/)
labs/                    # laboratórios isolados (P2P, sockets, Lamport, mini-DFS...)
src/
  gateway/AgroLens.Gateway
  building-blocks/AgroLens.BuildingBlocks.Contracts   # eventos (apenas contratos)
  building-blocks/AgroLens.BuildingBlocks.Messaging   # abstrações técnicas (IEventBus, Outbox, Inbox)
  services/
    catalog/   AgroLens.Catalog.{Domain,Application,Infrastructure,Api}
    inventory/ AgroLens.Inventory.{...}
    orders/    AgroLens.Orders.{...}
    payments/  AgroLens.Payments.{...}
    notifications/ AgroLens.Notifications.{...}
tests/                   # <Service>.{Domain,Application}.UnitTests, <Service>.Api.IntegrationTests, load/, chaos/
deploy/                  # docker-compose, realm do Keycloak, prometheus, grafana
```

## Regras

- Namespace: `AgroLens.<Service>.<Layer>`.
- Um `Dockerfile` por serviço, dentro da pasta do `Api`.
- Nenhum `ProjectReference` entre serviços. Apenas para `BuildingBlocks`.
- Cada serviço é versionado e publicado de forma independente.
