# Experimento 03: troca de emissor após renomear para AgroLens

- **Spec relacionada:** `.kiro/specs/03-rename-agrolens`
- **Data:** 2026-11-26
- **Situação:** executado em 2026-11-26 (~11:25 -03:00). Resultados abaixo.

## Objetivo
Verificar que um token emitido pelo realm antigo `orderhub` é rejeitado pelos serviços após a renomeação, e que um token do realm `agrolens` é aceito. Identificar nos logs o motivo do `401`.

## Conceito de SD
Segurança em sistemas distribuídos: confiança entre servidores de recursos e provedor de identidade (emissor, audience e chave de assinatura validados por cada serviço).

## Hipótese
- Token antigo: `401` em `/me` e em `/catalog/v1/products`. O motivo esperado é emissor/audience diferentes (`iss=.../realms/orderhub`, `aud=orderhub-api`) e/ou assinatura de uma chave que não existe mais, pois o Keycloak foi recriado com `down -v`.
- Token novo: `200` em ambos.

## Ambiente
- Windows, PowerShell, Docker Compose, projeto `agrolens` com 8 containers `healthy` (Tarefa 7).
- Keycloak em `http://localhost:8180`, Gateway em `http://localhost:5000`.
- Token antigo: `c:\Documents\Repositorios\agrolens-exp\alice-orderhub-token.txt` (emitido em 2026-11-26 09:52, vida de 1 h). O `exp` já passou, então o `401` pode ter causa mista (expiração, emissor, chave). Para isolar o motivo, decodifique o payload e compare com a mensagem do log.

## Procedimento (reprodutível)
```powershell
cd c:\Documents\Repositorios\agrolens-exp
# 1. Token novo (o script imprime iss/aud e o status de /me)
.\pkce-login.ps1 -User alice -Password alice123   # para salvar o token, grave $access em alice-agrolens-token.txt

# 2. Chamadas
$old = (Get-Content alice-orderhub-token.txt -Raw).Trim()
$new = (Get-Content alice-agrolens-token.txt -Raw).Trim()
foreach ($t in $old,$new) { foreach ($u in 'me','catalog/v1/products') {
  curl.exe -s -i -H "Authorization: Bearer $t" "http://localhost:5000/$u" | Select-Object -First 8 } }

# 3. Motivo do 401
cd c:\Documents\Repositorios\sistemas-distribuidos
docker logs agrolens-catalog --since 15m 2>&1 | Select-String 'IDX|Bearer|401|issuer|signature|expired'
docker logs agrolens-gateway --since 15m 2>&1 | Select-String 'IDX|Bearer|401|issuer|signature|expired'
```

## Resultados
Execução em 2026-11-26 às ~11:25 (-03:00). Tokens não são registrados aqui.

| Token | `iss` / `aud` | `/me` | `/catalog/v1/products` | Motivo informado |
|---|---|---|---|---|
| antigo (`orderhub`) | `.../realms/orderhub` / `orderhub-api` | `401` | `401` | `WWW-Authenticate: Bearer error="invalid_token", error_description="The token expired at '11/26/2026 13:52:23'"` (UTC) |
| novo (`agrolens`) | `.../realms/agrolens` / `agrolens-api` | `200` | `200` (`{"items":[],"page":1,"pageSize":20,"totalCount":0}`) | n/a |

- O token antigo expirou às 10:52 (-03:00), cerca de 33 min antes da chamada.
- `/me` com o token novo retornou `preferred_username=alice` e os escopos `catalog.read`, `catalog.write`, `inventory.read` e `inventory.write`.
- Os logs de `agrolens-catalog` e `agrolens-gateway` (últimos 15 min), filtrados por `IDX|Bearer|401|issuer|signature|expired|invalid_token|Unauthorized`, não retornaram nenhuma linha. O motivo do `401` veio apenas do cabeçalho `WWW-Authenticate` da resposta.

## Análise
- O token novo é aceito: emissor `agrolens` e audience `agrolens-api` batem com a configuração dos serviços.
- O token antigo foi rejeitado, mas o motivo reportado foi expiração. A validação de tempo de vida ocorreu antes das de emissor, audience e assinatura, então este experimento **não isola** o efeito da troca de emissor. A hipótese de rejeição por emissor/audience/chave não foi confirmada nem refutada.
- Os serviços não escrevem o motivo do `401` nos logs no nível atual. A fonte do motivo é o cabeçalho da resposta.
- Limitação: o token antigo tinha vida de 1 h e já estava vencido. Para isolar o emissor seria preciso um token do realm `orderhub` ainda válido, o que exige o realm antigo no ar e não é possível após `down -v`.

## Conclusão
O token do realm `agrolens` autentica em `/me` e em `/catalog/v1/products` (`200`). O token do realm `orderhub` recebe `401` nos dois endpoints, com motivo `token expired`. A rejeição específica por emissor não foi demonstrada. Esta lacuna fica registrada como limitação do experimento.
