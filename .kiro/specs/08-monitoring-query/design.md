# Design: Consulta integrada por período

## Visão geral
O Monitoring implementa o padrão *API composition*: recebe o período, valida, dispara duas chamadas HTTP (Climate e Images) em paralelo com o token do usuário, combina e associa por tempo. Não guarda estado. A tela em `/app` consome só o Monitoring (consulta) e o Images (envio e conteúdo das fotos).

## Decisões (com links para ADRs)
- **ADR 0012 — Consulta por composição com degradação parcial:** serviço próprio em vez de lógica no Gateway (o Gateway continua só roteando) e em vez de *read model* replicado (que exigiria eventos de temperatura, que o InfluxDB externo não publica).
- **Propagação do token do usuário** (ADRs 0006/0007): o Monitoring repassa o `Authorization` recebido. Images e Climate aplicam as próprias policies (defesa em profundidade). O token do `viewer` já tem `images.read` e `climate.read`.
- **Associação temporal no servidor:** regra única, testável, sem depender do relógio ou fuso do navegador. Algoritmo: medições ordenadas + busca binária por imagem, O((n + m) log n).
- **Tela sem framework:** evolui o `app.js` atual (PKCE em JS puro). Imagens buscadas com `fetch` + token e exibidas via `URL.createObjectURL` (o `<img src>` não envia o header `Authorization`).

## Arquitetura lógica e física
```mermaid
sequenceDiagram
    participant B as /app (viewer)
    participant G as Gateway
    participant M as Monitoring
    participant C as Climate
    participant I as Images
    B->>G: GET /monitoring/v1/timeline?from&to (JWT)
    G->>M: encaminha
    par
        M->>C: GET /v1/temperatures (mesmo JWT)
    and
        M->>I: GET /v1/images?from&to&page (mesmo JWT)
    end
    M->>M: associa foto ↔ medição mais próxima
    M-->>B: 200 { temperatures, images, sources }
    B->>G: GET /images/v1/images/{id}/content (JWT)
```
Porta de dev `5003:8080`; rede `internal`; rota `/monitoring/{**rest}` no YARP.

## Contratos
### API HTTP/gRPC
`GET /v1/timeline?from&to` (policy `MonitoringRead`):
```json
{
  "from": "2026-11-10T17:00:00Z", "to": "2026-11-10T18:00:00Z",
  "sources": { "climate": "ok", "images": "ok" },
  "temperatures": [ { "timestamp": "2026-11-10T17:20:00Z", "value": 27.4, "sensor": "greenhouse-1" } ],
  "images": [ {
    "id": "...", "capturedAt": "2026-11-10T17:23:00Z", "status": "Completed",
    "contentUrl": "/images/v1/images/.../content",
    "detections": [ { "className": "cup", "confidence": 0.81, "x": 120, "y": 64, "width": 90, "height": 110 } ],
    "ocr": { "text": "CAFÉ", "languages": "por+eng" },
    "nearestReading": { "timestamp": "2026-11-10T17:20:00Z", "value": 27.4, "deltaSeconds": 180 }
  } ],
  "imagesTruncated": false
}
```
Clientes tipados `IClimateClient` e `IImagesClient` (portas na Application; `HttpClient` + `AddStandardResilienceHandler`, timeout total 4 s cada) em Infrastructure.
### Eventos publicados / consumidos
Nenhum.

## Modelo de dados
Sem persistência. Domínio: `Timeline`, `TimelineImage`, `TemperaturePoint`, `TemporalMatcher` (serviço de domínio puro com a regra de tolerância).

## Fluxos e tratamento de falhas
- `Task.WhenAll` com tratamento individual: cada cliente devolve `Result<T>`; erro vira `sources.x = "unavailable"`.
- `401`/`403` vindos de uma fonte não são "indisponível": propagar o status (indica erro de configuração de scopes ou token expirado).
- `CorrelationId` e `traceparent` repassados nas duas chamadas.
- Tela: token expirado → refresh; falha no refresh → reinicia login (comportamento atual).

## Segurança (escopos e policies)
`MonitoringRead` no endpoint. O Monitoring não usa `client_credentials` nem eleva privilégio: o que o usuário não pode ver diretamente, também não vê pela composição. Repasse do header só para os hosts configurados (`Monitoring:ClimateBaseUrl`, `Monitoring:ImagesBaseUrl`).

## Observabilidade (métricas, logs, traces)
`monitoring_timeline_duration`, `monitoring_source_failures_total{source}`, `monitoring_images_returned` (histograma). Trace com os spans das duas chamadas lado a lado (evidência visual do paralelismo).

## Testes (unitário, integração, arquitetura, carga, caos)
- Unitários: `TemporalMatcher` (vazio, empate, fora da tolerância, foto antes da primeira medição).
- Integração: `WebApplicationFactory` com `HttpMessageHandler` falso para Climate/Images: ok/ok, falha/ok, ok/falha, falha/falha, 403 propagado.
- Arquitetura: NetArchTest.
- Carga: experimento k6.
- Tela: roteiro manual no relatório (prints), sem testes automatizados de UI.

## Riscos e alternativas descartadas
- **Composição no navegador** (tela chama Climate e Images direto): descartado; a regra de associação ficaria no cliente e não haveria experimento de falha parcial no backend.
- **Muitas fotos no período:** limite `MaxImages` + `imagesTruncated`; paginação real na tela fica para depois do MVP.
- **Fuso:** backend só UTC; conversão apenas na tela. Divergência de fuso do InfluxDB tratada no Climate (spec 06).
