# Experimento 05: upload de imagens com o RabbitMQ indisponível

- **Spec relacionada:** `05-images-ingestion`
- **Data:** 2026-11-28 (UTC)
- **Conceito de SD exercitado:** troca de mensagens e middleware. O Outbox desacopla no tempo o upload (síncrono, local) da publicação (assíncrona), com entrega *at-least-once*.
- **Evidência produzida:** este relatório, com medições de um único experimento real.

## Hipótese
Com Outbox, a disponibilidade do upload não depende da disponibilidade do broker, e nenhuma mensagem se perde quando o broker volta.

## Ambiente
Docker Compose local (Windows): `gateway`, `images`, `postgres-images`, `rabbitmq`, `keycloak`. O `images` publica `ImageUploadedV1` na exchange `agrolens.events` (topic, durável) com *publisher confirms*, `mandatory` e entrega persistente. A fila `vision.image-uploaded.v1` é quorum e durável, já declarada por execuções anteriores (a spec 07 ainda não existe, então nada consome a fila).

## Procedimento
1. `bob` (`uploader`) obtém token pelo fluxo Authorization Code + PKCE (`agrolens-web`) e envia 30 JPEGs em sequência, um por vez, por `POST http://localhost:5000/images/v1/images` (Gateway), com `capturedAt` distinto. Cada arquivo tem 50 KB de bytes aleatórios com assinatura JPEG. Intervalo de 0,5 s entre uploads.
2. Antes do upload 11: `docker stop agrolens-rabbitmq`. Antes do upload 21: `docker start agrolens-rabbitmq`.
3. Depois de cada upload: consulta ao banco, `select count(*) from outbox_messages where processed_at is null`.
4. Após o 30º upload, mesma consulta a cada ~1 s até zerar. Ao final, contagem em `images`, `outbox_messages` e na fila (`rabbitmqctl list_queues`).

## Resultados medidos
Estado inicial: 2 imagens, 2 linhas no Outbox (nenhuma pendente), 1 mensagem na fila.

Tempo `time_total` do `curl` por fase (10 uploads cada, em ms):

| Fase | Uploads | Status | Mínimo | Mediana | Média | Máximo |
|---|---|---|---|---|---|---|
| Broker no ar | 1–10 | 10 × `202` | 13,0 | 17,2 | 23,3 | 64,2 |
| Broker parado | 11–20 | 10 × `202` | 13,6 | 18,6 | 169,6 | 823,8 |
| Broker de volta | 21–30 | 10 × `202` | 12,4 | 34,0 | 41,0 | 89,1 |

Na fase com o broker parado, 8 de 10 uploads ficaram entre 13,6 e 54,5 ms. Os dois restantes (uploads 12 e 13) levaram 823,8 ms e 698,5 ms. A causa não foi investigada; ocorreram logo após a parada do broker, enquanto o publisher falhava na conexão.

Outbox pendente (leitura logo após cada upload):

| Momento | Pendentes |
|---|---|
| Broker no ar (uploads 1–10) | 0 a 2 (o publisher varre a cada 1 s) |
| Broker parado (uploads 11–20) | cresce 1, 2, 3, ..., 10 |
| Broker de volta (uploads 21–30) | continua crescendo, 11 a 20; não cai |
| Fim dos uploads (t = 30,3 s) | 20 |
| Primeira leitura com 0 pendentes (t = 49,3 s) | 0 |

O broker foi religado em t = 20,2 s (contado do início da série de uploads). O Outbox esvaziou em t = 49,3 s, ou seja, 29,1 s após o `docker start`, mesmo com as 10 últimas mensagens sendo geradas já com o broker no ar. O log do `images` mostra `BrokerUnreachableException` com `Connection refused` durante a queda e uma mensagem na tentativa 4 (`attempts` máximo = 4, em 1 linha). O intervalo é compatível com o backoff exponencial de 1 s a 30 s do design, mas o experimento não mediu a relação diretamente.

Estado final:

| Item | Início | Fim | Diferença |
|---|---|---|---|
| Linhas em `images` | 2 | 32 | +30 |
| Linhas em `outbox_messages` | 2 | 32 | +30 |
| Pendentes no Outbox | 0 | 0 | |
| Mensagens em `vision.image-uploaded.v1` | 1 | 31 | +30 |
| Mensagens em `vision.image-uploaded.v1.dlq` | 0 | 0 | |

A leitura da fila logo após o esvaziamento do Outbox mostrou 11 mensagens, e uma leitura posterior, feita após o fim do experimento, mostrou 31. A primeira leitura veio de `rabbitmqctl list_queues` em fila quorum e estava defasada; a explicação é inferida, pois o experimento não repetiu a leitura em intervalos curtos. O valor correto é o da leitura posterior, coerente com as 30 linhas novas no Outbox.

## Conclusão
- A hipótese foi confirmada nesta execução: 30 respostas `202`, 30 mensagens novas na fila, nenhuma na DLQ, Outbox zerado.
- Com o broker parado, o upload continuou funcionando e a mediana da latência (18,6 ms) ficou próxima à da fase normal (17,2 ms). A média subiu por causa de dois uploads lentos, de causa não identificada.
- O esvaziamento do Outbox levou 29,1 s após a volta do broker. É o custo do backoff e não é perda: a mensagem fica retida e é entregue depois.

## Limitações
- Uma única execução, 10 amostras por fase; sem repetição nem intervalo de confiança.
- A métrica `outbox_pending` prevista no design ainda não está implementada no `images`; o tamanho do Outbox foi medido por consulta SQL ao `postgres-images`, não por Prometheus.
- Não foi verificada duplicidade de mensagens por conteúdo; a contagem final (+30) é compatível com entrega única, mas só a contagem foi medida.
- Latência medida pelo `curl` no Gateway, no mesmo host dos contêineres.

## Reprodução
Gerar o token de `bob`, enviar os 30 uploads com o formulário `file` e `capturedAt`, e executar `docker stop agrolens-rabbitmq` antes do 11º e `docker start agrolens-rabbitmq` antes do 21º. Consultas usadas: `docker exec agrolens-postgres-images psql -U agrolens -d agrolens_images -c "select count(*) from outbox_messages where processed_at is null"` e `docker exec agrolens-rabbitmq rabbitmqctl list_queues name messages`.
