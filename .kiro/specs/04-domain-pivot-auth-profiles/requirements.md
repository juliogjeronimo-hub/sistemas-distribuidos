# Requisitos: Pivô de domínio e perfis de acesso

> **Pré-requisito:** spec `03-rename-agrolens` concluída. A `05`, a `06` e a `08` dependem das roles, scopes e policies criados aqui.

## Contexto
Depois da renomeação, o código ainda é um e-commerce: Catalog com `Product`/`Money`, scopes `catalog.*`/`inventory.*`, roles `customer`/`admin` e auto-cadastro aberto. A especificação (`docs/especificacao-monitoramento-agricola.md`, RF-01 e RF-02) pede dois perfis: **envio de imagens** e **consulta**, com a restrição aplicada no backend (`401` sem credencial, `403` sem permissão).

Esta spec remove o domínio de e-commerce, transforma o Catalog no **esqueleto do serviço Images** (mantendo tudo o que é técnico) e troca o modelo de autorização. O OAuth existente (Keycloak, Authorization Code + PKCE, `client_credentials`, validação local do JWT, `/me`, `/app`) é preservado.

## Conceito de SD exercitado
- **Tópico da disciplina:** segurança em sistemas distribuídos: autorização distribuída por escopo e papel, defesa em profundidade (Gateway e serviço validam o token) e menor privilégio.
- **Premissas do modelo de sistema:** o cliente não é confiável (pode chamar a API direto, sem a interface); tokens trafegam entre serviços; o ambiente do professor já sofreu acesso indevido.

## Requisitos (EARS)
1. O SISTEMA DEVE ter as realm roles `viewer` (consulta) e `uploader` (envio); `admin` permanece reservada para operação; `customer` deixa de existir.
2. O SISTEMA DEVE ter os client scopes `images.read`, `images.write`, `climate.read` e `monitoring.read`, todos com audience mapper `agrolens-api`; os scopes `catalog.*` e `inventory.*` deixam de existir.
3. O SISTEMA DEVE expor as policies `ImagesRead` (scope `images.read` E role `viewer`), `ImagesWrite` (scope `images.write` E role `uploader`), `ClimateRead` (scope `climate.read` E role `viewer`) e `MonitoringRead` (scope `monitoring.read` E role `viewer`), além de `AdminOnly`.
4. O SISTEMA DEVE manter o auto-cadastro desligado e não atribuir `viewer` nem `uploader` por padrão a novos usuários.
5. QUANDO `alice` (viewer) chamar `GET /images/v1/images`, O SISTEMA DEVE responder `200`; QUANDO `bob` (uploader) chamar o mesmo endpoint, O SISTEMA DEVE responder `403`.
6. QUANDO uma requisição sem token chegar a um endpoint protegido, O SISTEMA DEVE responder `401` no Gateway e também no serviço chamado diretamente.
7. O SISTEMA DEVE manter `GET /me` mostrando as novas roles e scopes.
8. O SISTEMA NÃO DEVE conter o domínio de e-commerce (`Product`, `Money`, endpoints `/v1/products`, migration `Initial` do catálogo, testes de produto).
9. O serviço Images DEVE nascer do esqueleto do Catalog com as quatro camadas, health checks (`/health/live`, `/health/ready` com banco e migrations pendentes), CorrelationId, OpenTelemetry, decorators e Result pattern preservados.

## Critérios de aceite
- [ ] Matriz de autorização (anônimo, `alice`, `bob`, `agrolens-cli`) × (`GET /me`, `GET /images/v1/images`) com os status esperados, nos testes de integração.
- [ ] `git grep -n "Product\|Money\|catalog\.\(read\|write\)\|inventory\." -- src tests deploy` vazio.
- [ ] `AgroLens.Images.{Domain,Application,Infrastructure,Api}` compilam; testes de arquitetura do Images passam.
- [ ] `/health/ready` do Images responde 200 com `postgres-images` no ar.
- [ ] Spec `02c-inventory-base` marcada como cancelada.
- [ ] Steering (`product.md`, `learning-objectives.md`, `structure.md`, `git-commits.md`, `keycloak-auth.md`), `docs/ideia-do-projeto.md` e `docs/mapa-disciplina.md` descrevem o domínio agrícola.
- [ ] ADR 0008 registrado.

## Evidência / experimento
- **Hipótese:** esconder botões na interface não protege nada; a autorização do backend recusa um `viewer` que chama a escrita direto, mesmo contornando o Gateway.
- **Procedimento:** com tokens de `alice`, `bob`, `agrolens-cli` e um token adulterado (payload alterado para incluir `uploader`, assinatura original), chamar `GET /images/v1/images` pelo Gateway (5000) e direto no Images (5001).
- **Métrica de sucesso:** status idênticos nos dois caminhos; token adulterado → `401` (assinatura inválida); nenhum `200` indevido.
- **Relatório:** `docs/experimentos/04-domain-pivot-auth-profiles.md`

## Fora de escopo
- Upload e persistência de imagens (spec 05), Climate (06), Vision (07), Monitoring (08).
- Gestão de usuários pela aplicação; usuários continuam no Keycloak.
- Papel de administrador com funções próprias (decisão pendente com o professor).
