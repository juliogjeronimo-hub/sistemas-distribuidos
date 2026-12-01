---
inclusion: always
---
# Collections Postman por tarefa

Ao concluir uma tarefa (ou uma spec) que **cria ou altera rotas HTTP** expostas pelo Gateway ou por um serviço, crie ou atualize a collection Postman correspondente antes de dar a tarefa como terminada. As collections são a evidência manual e reproduzível do contrato HTTP, complementando os testes de integração.

## Quando se aplica

- Endpoint novo, removido ou com contrato alterado (rota, parâmetros, corpo, status, headers, policy de autorização).
- Rota nova ou alterada no YARP (`src/Gateway/**/appsettings*.json`).
- Mudança de comportamento observável em `/health/*`, `/metrics` ou `X-Correlation-Id`.

Não se aplica a tarefas sem superfície HTTP: domínio, handlers internos, consumers/`Worker` sem endpoints, testes, documentação e infraestrutura que não muda rotas. Nesses casos, registre na conclusão da tarefa que não houve collection a criar.

## Onde e como

- Uma collection por serviço: `docs/testing/postman/<service>.postman_collection.json` (Postman v2.1). Se a collection do serviço já existe, atualize-a em vez de criar outra.
- Variáveis novas (URL direta do serviço, ids, janelas de tempo) entram em `AgroLens.postman_environment.json`. Tokens são reaproveitados da collection `auth` (`cli_token`, `alice_token`, `bob_token`); nunca grave tokens ou secrets reais nos arquivos.
- `url` sempre como string (o Newman não interpreta `raw` sem `host`/`path`).
- Todo request tem `pm.test` com o status esperado e, quando relevante, corpo, `Content-Type` (`application/problem+json` nos erros) e headers.

Estrutura mínima da collection:

1. **Autorização:** anônimo → `401`; token sem permissão (`cli` ou perfil errado) → `403`, cobrindo cada policy da rota.
2. **Caminho feliz** com o perfil autorizado, afirmando o formato da resposta.
3. **Validação:** um request por regra de entrada da spec (`400` com `ProblemDetails`).
4. **Direto no serviço** (porta de dev): `401` sem token, `200` com token, `/health/live`, `/health/ready`, `/metrics` e eco de `X-Correlation-Id`.
5. **Falha injetada (manual)**, quando a spec tiver requisito de tolerância a falhas: pasta separada, com o comando (`docker pause`/`unpause`) na descrição, excluída do `run-newman.bat`.

## Junto com a collection

- Atualizar `docs/testing/postman/README.md`: tabela de arquivos, pré-requisitos, ordem de execução e a tabela rota × perfil × status do serviço.
- Incluir a collection em `docs/testing/postman/scripts/run-newman.bat` (com `--folder` para excluir pastas manuais).
- Afirmar o comportamento **atual**. Divergência entre código e spec vira achado numerado na seção "Achados conhecidos" do README, não uma asserção que falha.
- Se o compose estiver no ar, executar a collection (Runner ou Newman) e atualizar "Última execução". Se não estiver, dizer isso explicitamente ao concluir a tarefa.