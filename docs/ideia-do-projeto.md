# AgroLens: ideia do projeto

> **Status:** v0.2, após o pivô de domínio (ADR 0008). Substitui o rascunho do e-commerce (OrderHub). As regras abaixo são ponto de partida e serão refinadas nas specs de cada fase (`.kiro/specs/`). Especificação detalhada do cenário: `docs/especificacao-monitoramento-agricola.md`.

## 1. Visão geral

O AgroLens é um **sistema distribuído de monitoramento agrícola**. Ele integra temperaturas já coletadas em um InfluxDB do professor com fotos enviadas por usuários autorizados, processadas automaticamente por YOLO (detecção de objetos) e Tesseract (OCR). Um cliente consulta um intervalo de data/hora e vê temperaturas, fotos e resultados da análise.

O propósito principal é **servir de laboratório para a disciplina de Sistemas Distribuídos** (Coulouris, Dollimore e Kindberg, 2007). O negócio é pequeno de propósito; o foco é arquitetura, comunicação, segurança, integração externa e processamento assíncrono.

**Princípio de projeto:** toda funcionalidade deve exercitar pelo menos um tópico da disciplina e produzir uma evidência (experimento reproduzível).

## 2. Atores

| Ator | Descrição |
|---|---|
| **Viewer** | Consulta temperaturas, imagens e resultados. Não escreve. |
| **Uploader** | Envia imagens. Também consulta. |
| **Sistema (serviços)** | Serviços que se autenticam entre si (`client_credentials`). |
| **Operador/Aluno** | Executa experimentos: derruba containers, injeta falhas, roda testes de carga. |

## 3. Escopo

**Dentro:** upload de imagens, armazenamento, processamento assíncrono com YOLO e Tesseract, consulta de temperaturas (somente leitura), consulta integrada por intervalo, autenticação e perfis, observabilidade, deploy em containers e VMs. Alertas são opcionais.

**Fora:** treinar modelos, criar sensores, escrever no InfluxDB, painel Grafana obrigatório, interface visual complexa.

## 4. Serviços, regras e tópicos de SD

### 4.1 Images

Recebe uploads autenticados, grava o arquivo (MinIO) e os metadados.

- RN-IMG-01: somente `uploader` envia imagens; `viewer` e `uploader` leem.
- RN-IMG-02: `CapturedAt` (horário da captura) é distinto de `UploadedAt` (recebimento).
- RN-IMG-03: o upload responde sem esperar a análise (`202 Accepted`); o estado é `Pending`, `Processing`, `Completed` ou `Failed`.
- RN-IMG-04: tipos e tamanho de arquivo são validados.

| Funcionalidade | Tópico de SD |
|---|---|
| Upload via Gateway | **Cliente-servidor**; transparência de localização |
| Arquivos no MinIO | **Arquivos distribuídos** |
| Perfis `viewer`/`uploader`, `401` × `403` | **Segurança**: autorização distribuída |
| Publicação de `ImageUploadedV1` via Outbox | **Troca de mensagens** confiável |

### 4.2 Vision

`Worker` que consome `ImageUploadedV1`, executa YOLO e Tesseract e persiste `Detection` e `OcrResult`.

- RN-VIS-01: processamento idempotente por `ImageId` (Inbox).
- RN-VIS-02: falha de análise leva a `Failed` com motivo, sem perder a imagem.
- RN-VIS-03: a precisão do modelo não é critério; a integração é.

| Funcionalidade | Tópico de SD |
|---|---|
| Consumo assíncrono | **Modelos de computação**; **processos e threads** |
| Mensagem duplicada | **Semânticas de entrega**; idempotência |
| Limite de CPU/memória do container | **Suporte de SO** (cgroups) |
| Várias instâncias do Worker | *Competing consumers*; **balanceamento** |

### 4.3 Climate

Lê temperaturas do InfluxDB (somente leitura).

- RN-CLI-01: nunca escreve no InfluxDB; credenciais só de leitura, fora do código.
- RN-CLI-02: o fuso e o formato dos timestamps são normalizados para UTC.

| Funcionalidade | Tópico de SD |
|---|---|
| Consulta a sistema externo | **Integração**; **tolerância a falhas** (timeout, retry, circuit breaker) |
| Cache de leituras (Redis) | **Replicação** e **consistência** (TTL) |

### 4.4 Monitoring

Compõe a `Timeline` de um intervalo a partir de Climate, Images e Vision.

- RN-MON-01: lista as medições e as imagens do intervalo, ordenadas pelo tempo.
- RN-MON-02: imagens pendentes aparecem com seu estado, nunca omitidas.
- RN-MON-03: se o Climate estiver indisponível, devolve as imagens com indicação de degradação parcial.

| Funcionalidade | Tópico de SD |
|---|---|
| Composição de serviços | **Cliente-servidor**; **middleware** |
| Resposta parcial sob falha | **Tolerância a falhas**; **consistência eventual** |

### 4.5 Alerts (opcional)

Avalia condições (temperatura fora do limite, objeto detectado, texto OCR) e registra alertas.

- RN-ALE-01: um alerta por ocorrência, sem duplicatas.

| Funcionalidade | Tópico de SD |
|---|---|
| Assinatura de eventos | **Comunicação em grupo**; pub/sub |
| Descarte de duplicatas | **Consumer idempotente** (Inbox) |

### 4.6 Identidade e acesso (Keycloak + Gateway)

- RN-AUTH-01: roles `viewer` e `uploader`; escopos `images.read`, `images.write`, `climate.read`, `monitoring.read`.
- RN-AUTH-02: Gateway **e** serviços validam o token (defesa em profundidade).
- RN-AUTH-03: serviço a serviço usa `client_credentials`.
- RN-AUTH-04: `/health/*` é público; todo o resto exige token.

## 5. Catálogo de eventos (rascunho)

| Evento | Publicado por | Consumido por |
|---|---|---|
| `ImageUploadedV1` | Images | Vision |
| `ImageAnalyzedV1` / `ImageAnalysisFailedV1` | Vision | Images, Alerts |
| `TemperatureThresholdExceededV1` | Climate | Alerts |

## 6. Matriz: tópico de SD → onde aparece

Ver `docs/mapa-disciplina.md`.

## 7. Cenários de falha para experimentos

| # | Cenário | O que se observa | Tópico |
|---|---|---|---|
| E1 | Derrubar o Images | Gateway responde 502/503; recuperação ao voltar | Detecção de falhas |
| E2 | Publicar `ImageUploadedV1` duas vezes | Uma única análise | Idempotência |
| E3 | Derrubar o Vision durante a análise | Mensagem reentregue; imagem não fica presa em `Processing` | Tolerância a falhas |
| E4 | InfluxDB lento ou fora | Timeout, retry, circuit breaker; Monitoring devolve resposta parcial | Resiliência |
| E5 | Parar o RabbitMQ e voltar | Outbox acumula e reenvia | Durabilidade |
| E6 | Escalar o Worker do Vision | Throughput e distribuição de mensagens | Balanceamento |
| E7 | Limitar CPU do Vision | Efeito no tempo de análise e na fila | Suporte de SO |
| E8 | Token ausente, `viewer` enviando imagem | `401` e `403` | Segurança |

## 8. Simplificações assumidas

- Modelos de IA pré-treinados; sem avaliação de precisão.
- Interface mínima (cliente simples ou HTTP).
- Segurança de produção (rotação de segredos, WAF) fora do escopo.

## 9. Questões em aberto

Lista completa em `docs/especificacao-monitoramento-agricola.md`, seção 13 (classes YOLO, fonte do horário da foto, regra de associação temporal, esquema do InfluxDB, regra de alarmes).

## 10. Glossário

- **Image / Detection / OcrResult / TemperatureReading / Timeline:** ver `.kiro/steering/product.md`.
- **Outbox:** tabela que guarda eventos na mesma transação do dado de negócio, publicados depois por um processo à parte.
- **Inbox:** registro de mensagens já processadas, usado para descartar duplicatas.
- **Idempotência:** repetir uma operação não altera o resultado após a primeira execução.
- **Consistência eventual:** os dados convergem com o tempo, não instantaneamente.
