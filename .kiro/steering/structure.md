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
  Gateway/AgroLens.Gateway
  building-blocks/AgroLens.BuildingBlocks.Contracts   # eventos (apenas contratos)
  building-blocks/AgroLens.BuildingBlocks.Messaging   # abstrações técnicas (IEventBus, Outbox, Inbox)
  building-blocks/AgroLens.BuildingBlocks.Auth        # policies e constantes de autorização
  Images/      AgroLens.Images.{Domain,Application,Infrastructure,Api}
  Climate/     AgroLens.Climate.{...}
  Vision/      AgroLens.Vision.{Domain,Application,Infrastructure,Worker}   # Worker consome eventos e roda YOLO/Tesseract
  Monitoring/  AgroLens.Monitoring.{...}
  Alerts/      AgroLens.Alerts.{...}                  # opcional
tests/                   # <Service>.{Domain,Application}.UnitTests, <Service>.Api.IntegrationTests, load/, chaos/
deploy/                  # docker-compose, realm do Keycloak, prometheus, grafana
```

Somente `Images` existe hoje; os demais serviços entram nas specs seguintes.

## Regras

- Namespace: `AgroLens.<Service>.<Layer>`.
- Um `Dockerfile` por serviço, dentro da pasta do `Api` (ou do `Worker`, no Vision).
- Nenhum `ProjectReference` entre serviços. Apenas para `BuildingBlocks`.
- Cada serviço é versionado e publicado de forma independente.
