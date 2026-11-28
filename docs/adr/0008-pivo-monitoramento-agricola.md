# ADR 0008: Pivô do domínio de e-commerce para monitoramento agrícola

- **Status:** Aceito
- **Data:** 2026-11-28

## Contexto
O projeto começou com um domínio de e-commerce (Catalog, Inventory, Orders, Payments) pensado para exercitar Saga com compensações, controle de concorrência de estoque e falhas injetáveis. A nova especificação da disciplina (`docs/especificacao-monitoramento-agricola.md`) pede um sistema de monitoramento agrícola: upload autenticado de imagens, leitura de temperaturas de um InfluxDB do professor, análise de imagens com YOLO e Tesseract, e consulta integrada por intervalo de tempo. O domínio antigo não atende a esses requisitos e o escopo de negócio deve ser mínimo, pois o objetivo é didático.

## Decisão
Adotar o domínio **AgroLens** com os serviços `Images`, `Climate`, `Vision`, `Monitoring` e `Alerts` (opcional), descritos em `.kiro/steering/product.md`. Perfis de acesso: `viewer` (somente leitura) e `uploader` (envia e lê). Fluxo central: `upload → análise → consulta`, associando temperatura e foto por `CapturedAt`.

### Reaproveitamento
- Fundação (Gateway YARP, Keycloak, RabbitMQ, PostgreSQL por serviço, Redis, Prometheus, Grafana, OpenTelemetry) permanece.
- `BuildingBlocks` (Auth, Messaging, Contracts) permanece; as policies passam a `ImagesRead`, `ImagesWrite`, `ClimateRead`, `MonitoringRead` e `AdminOnly`.
- O esqueleto do Catalog vira o `Images` (Clean Architecture, handlers sem mediator, decorators, `Result`, `PaginatedResponse`, `ICurrentUser`, NetArchTest).
- OAuth 2.0 Authorization Code + PKCE (ADR 0007) permanece.

### Removido
- Entidades e casos de uso de produto, `Money`, migration inicial do Catalog e testes associados.
- Roles `customer` e scopes `catalog.*` e `inventory.*`.
- Specs de `02c-inventory-base`, marcadas como canceladas pelo pivô.

### Conceitos de Sistemas Distribuídos
| Saem | Entram |
|---|---|
| Saga com compensações | Competing consumers (réplicas do `Vision` na mesma fila) |
| Controle de concorrência de estoque | Integração com sistema externo somente leitura (InfluxDB) com resiliência e cache |
| Payments com falhas injetáveis | Composição de serviços (`Monitoring` combina `Climate`, `Images` e `Vision`) |
| | Consistência eventual do estado da imagem (`Pending`, `Completed`, `Failed`) |
| | Processamento assíncrono com Outbox e idempotência |

Saga, concorrência de estoque e falhas de pagamento podem voltar como experimento isolado em `labs/`.

## Alternativas consideradas
- **Manter o e-commerce e acrescentar imagens:** rejeitada. Mistura domínios, aumenta o escopo e não atende à especificação.
- **Recomeçar o repositório do zero:** rejeitada. Descarta a fundação já validada (autenticação, mensageria, observabilidade, CI).
- **Manter Saga no sistema principal:** rejeitada. Sem transação distribuída no novo fluxo, a Saga seria artificial; fica em `labs/`.

## Consequências
### Positivas
- Escopo alinhado à especificação e ao professor.
- Fundação reaproveitada; o pivô custa principalmente renomeação e troca de perfis.
- Novos conceitos (consumidores concorrentes, integração externa, composição) têm exercício natural no fluxo.

### Negativas
- Perda do código e dos experimentos de Saga e estoque no sistema principal.
- Mudança de identificadores (`catalog` → `images`) quebra clientes, rotas e configurações existentes (`/images/{**rest}`).
- Dependência do InfluxDB do professor, fora do nosso controle.

## Conceito da disciplina relacionado
**Conceito exercitado:** arquitetura de sistemas distribuídos em microsserviços, com processamento assíncrono, troca de mensagens, integração externa e composição de serviços.

**Evidência:** experimento reproduzível de autorização por perfil, registrado em `docs/experimentos/04-domain-pivot-auth-profiles.md` (`alice` com `GET /images/v1/images` retorna 200, `bob` retorna 403, sem token retorna 401). Os experimentos de competing consumers, resiliência do Climate e consistência eventual serão registrados nas specs dos serviços correspondentes.
