# ADR 0012: Consulta integrada por composição com degradação parcial

- **Status:** Aceito
- **Data:** 2026-12-03

## Contexto
O `viewer` precisa ver, para um período, as temperaturas do InfluxDB (via `Climate`) e as fotos com estado, detecções e OCR (via `Images`), com cada foto ligada à medição mais próxima no tempo (RF-08, fluxo 6.3 da especificação). Os dados estão em dois serviços com bancos próprios, que falham de forma independente. O InfluxDB pertence ao professor, é somente leitura e não publica eventos. Regras do projeto: nenhum serviço lê o banco de outro, o Gateway só roteia e as APIs são *resource servers* que aplicam as próprias policies.

**Conceito da disciplina exercitado:** cliente-servidor em vários níveis e composição de serviços (chamadas paralelas, propagação de identidade); tolerância a falhas parciais (resposta degradada quando uma fonte cai); tempo em sistemas distribuídos (timestamps de fontes diferentes, associação temporal em UTC).

## Decisão
Criar o serviço `Monitoring` (`AgroLens.Monitoring.{Domain,Application,Infrastructure,Api}`), sem banco, que implementa *API composition* em `GET /v1/timeline?from&to` (policy `MonitoringRead`, rota `/monitoring/{**rest}` no YARP).

- O `GetTimelineHandler` valida o intervalo com as regras do `Climate` (`from < to`, no máximo 31 dias) e chama `IClimateClient` e `IImagesClient` em paralelo (`Task.WhenAll`). Cada porta devolve `Result<T>`.
- **Propagação do token do usuário:** o `CallerContextHandler` repassa `Authorization` e `X-Correlation-Id` apenas para os hosts configurados em `Monitoring:ClimateBaseUrl` e `Monitoring:ImagesBaseUrl`. O `Monitoring` não usa `client_credentials` nem eleva privilégio: o que o usuário não vê diretamente também não vê pela composição. `Climate` e `Images` continuam aplicando suas policies (defesa em profundidade, ADRs 0006/0007).
- **Degradação parcial:** falha ou timeout de uma fonte resulta em `200` com os dados da outra e `sources.<fonte> = "unavailable"`; falha das duas resulta em `503`. `401`/`403` vindos de uma fonte não contam como indisponibilidade e são propagados, porque indicam token expirado ou scopes mal configurados.
- **Resiliência:** `AddStandardResilienceHandler` em cada cliente, com timeout total de 4 s (retries incluídos) e 2 s por tentativa. O pior caso da consulta paralela fica perto de 4 s.
- **Paginação transparente** das imagens até `Monitoring:MaxImages` (padrão 200), com `imagesTruncated = true` quando houver mais.
- **Associação temporal no servidor:** o `TemporalMatcher` (serviço de domínio puro) ordena as medições e faz busca binária por imagem, O((n + m) log n). Cada foto recebe a medição de menor `|capturedAt − timestamp|` dentro de `Monitoring:MatchToleranceMinutes` (padrão 10); fora da tolerância, `nearestReading = null`. Em empate, fica a medição anterior. Tudo em UTC; a conversão para `America/Sao_Paulo` acontece só na tela.
- A chave `Monitoring:ParallelFetch` (padrão `true`) troca para chamadas sequenciais e existe para o experimento comparar as duas formas.

## Alternativas consideradas
- **Composição no Gateway:** rejeitada. O Gateway passaria a ter regra de negócio e deixaria de ser só roteamento; a lógica ficaria fora de um serviço testável com Clean Architecture.
- **Read model replicado no `Monitoring`:** rejeitada. Exigiria eventos de temperatura, que o InfluxDB externo não publica, além de banco e consumidores próprios. A consistência eventual do estado da imagem já é exercitada pelo fluxo `Images` → `Vision`.
- **Composição no navegador** (a tela chama `Climate` e `Images` direto): rejeitada. A regra de associação ficaria no cliente, dependente do relógio e do fuso do navegador, e não haveria experimento de falha parcial no backend.

## Consequências
### Positivas
- Latência da consulta perto da fonte mais lenta, e não da soma das duas.
- Uma fonte fora não derruba a consulta; a resposta indica qual fonte faltou.
- Regra de associação única, determinística e coberta por testes unitários.
- Sem estado nem banco: o serviço escala horizontalmente sem coordenação.

### Negativas
- Cada consulta gera duas chamadas às fontes; sem cache (fase 12), a carga do `Monitoring` recai sobre `Climate` e `Images`.
- O token do usuário precisa ter os scopes das duas fontes (`images.read`, `climate.read`); erro de configuração no Keycloak aparece como `403` na consulta integrada.
- Períodos com mais de `MaxImages` fotos são truncados; paginação real na tela fica para depois do MVP.
- O contrato do `Monitoring` acompanha os contratos HTTP de `Climate` e `Images`; mudanças neles exigem ajuste nos clientes.

## Evidência
- Testes unitários do `TemporalMatcher` (vazio, empate, fora da tolerância, foto antes da primeira medição) em `AgroLens.Monitoring.Domain.UnitTests`.
- Testes de integração com fontes simuladas (`WebApplicationFactory` + `HttpMessageHandler` de teste): ok/ok, falha/ok, ok/falha, falha/falha e `403` propagado; matriz de autorização; testes de arquitetura com NetArchTest.
- Validação manual da tarefa 8: `Climate` parado resulta em `200` com `sources.climate = "unavailable"`; `Climate` e `Images` parados resultam em `503`.
- Experimento k6 sequencial × paralelo (`Monitoring:ParallelFetch`) e `Climate` parado por 30 s: `docs/experimentos/08-monitoring-query.md` (tarefa 11).

## Referências
- Spec: `.kiro/specs/08-monitoring-query/` (requisitos 1 a 5 e design).
- ADR 0007: OAuth Authorization Code com PKCE.
- ADR 0008: pivô para monitoramento agrícola.
- ADR 0010: leitura do InfluxDB via API HTTP com resiliência.
