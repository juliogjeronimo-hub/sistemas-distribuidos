# Design: Pivô de domínio e perfis de acesso

## Visão geral
Três movimentos: (1) **identidade**: realm com roles e scopes novos; (2) **código**: policies novas no `BuildingBlocks.Auth` e Catalog movido para Images sem o domínio de produto; (3) **documentação viva**: steering e docs passam a descrever o domínio agrícola, para que o agente não proponha mais funcionalidades de e-commerce.

## Decisões (com links para ADRs)
- **ADR 0008 — Pivô para monitoramento agrícola:** registra a troca de domínio, o que é reaproveitado e o destino dos conceitos de SD do roadmap antigo (Saga e Payments saem; competing consumers, integração externa e composição entram).
- **Mover em vez de recriar:** `git mv src/Catalog → src/Images` preserva o histórico de `Program.cs`, health checks, decorators e testes técnicos.
- **Autorização = escopo E papel**, mesma regra da 02a. O escopo diz o que o client pode pedir; o papel diz o que o usuário pode fazer.
- **Leitura exige `viewer`, escrita exige `uploader`.** Um usuário pode ter os dois papéis. `bob` fica só com `uploader` para que a matriz mostre o `403` na leitura.
- **Auto-cadastro desligado:** com ele ligado, qualquer pessoa ganharia acesso de leitura. Isso contraria RF-02 e os cuidados da seção 9 da especificação.
- **`agrolens-cli` sem roles de usuário:** recebe `403` em todos os endpoints de negócio. Chamadas serviço a serviço continuam propagando o token do usuário (ADRs 0006 e 0007).

## Arquitetura lógica e física
Sem serviço novo. `catalog` vira `images` no compose (mesma porta 5001), `postgres-catalog` vira `postgres-images` e a rota do YARP `/catalog/{**rest}` vira `/images/{**rest}`.

## Contratos
### API HTTP/gRPC
| Rota (via Gateway) | Policy | Observação |
|---|---|---|
| `GET /me` | autenticado | inalterado |
| `GET /images/v1/images?page&pageSize` | `ImagesRead` | lista paginada; vazia nesta spec (a tabela nasce na 05) |

Erros em `ProblemDetails` (títulos em inglês).
### Eventos publicados / consumidos
Nenhum.

## Modelo de dados
`ImagesDbContext` sem entidades de negócio nesta spec. A migration `Initial` do catálogo é removida e o volume de dev é recriado. A migration `InitialImages` nasce na 05 junto com o aggregate `Image`.

## Realm (`deploy/keycloak/agrolens-realm.json`)
| Item | Valor |
|---|---|
| `registrationAllowed` | `false` |
| Roles | `viewer`, `uploader`, `admin` |
| Default role | `default-roles-agrolens` sem `viewer`/`uploader` |
| Users (dev) | `alice`/`alice123` → `viewer`; `bob`/`bob123` → `uploader` |
| Client scopes | `images.read`, `images.write`, `climate.read`, `monitoring.read`, `realm-roles` |
| `agrolens-web` | default scopes acima; PKCE S256; access token 300 s; refresh ligado |
| `agrolens-cli` | default scopes acima; sem roles de serviço |

## Fluxos e tratamento de falhas
- Token sem `roles` → policy falha → `403`.
- Token de outro realm ou assinatura inválida → `401` (JwtBearer).
- `/app`: o botão "Listar produtos" vira "Listar imagens" (`/images/v1/images`). A tela completa vem na 08.

## Segurança (escopos e policies)
```csharp
public static class Policies
{
    public const string ImagesRead = "ImagesRead";
    public const string ImagesWrite = "ImagesWrite";
    public const string ClimateRead = "ClimateRead";
    public const string MonitoringRead = "MonitoringRead";
    public const string AdminOnly = "AdminOnly";
}
```
Registradas uma vez em `AddAgroLensJwtAuth`. Os serviços usam `RequireAuthorization(Policies.X)`; nenhum handler checa role.

## Observabilidade (métricas, logs, traces)
Logs de autorização negada (`policy`, `sub`, rota) em nível `Information`, sem o token. `service.name = agrolens-images`.

## Testes (unitário, integração, arquitetura, carga, caos)
- Arquitetura (NetArchTest) do Images: mesmas regras do Catalog com o namespace novo.
- Matriz de autorização (integração, `TestTokenGenerator` com roles/scopes novos).
- Removidos: `ProductTests`, `MoneyTests`, `ProductRepositoryIntegrationTests`. Mantidos e renomeados: health, CorrelationId, métricas, cadeia de decorators (com um handler de listagem real).

## Riscos e alternativas descartadas
- **Criar Images do zero e apagar Catalog:** descartado; perde o histórico e refaz código que já funciona.
- **Fine-grained authorization do Keycloak (UMA/Authorization Services):** descartado; mais complexo e a stack já define policies no backend.
- **Manter `customer`/`admin` com significado novo:** descartado; nomes ligados ao domínio antigo confundem a matriz e a apresentação.
