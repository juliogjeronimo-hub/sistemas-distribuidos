---
inclusion: always
---
# Objetivos de aprendizagem

O projeto exercita a disciplina de Sistemas Distribuídos no domínio de monitoramento agrícola (Images, Climate, Vision, Monitoring, Alerts). Objetivos: avaliar arquitetura física e lógica, analisar operação e desempenho, aplicar alta disponibilidade e balanceamento de carga, e usar VMs e ferramentas de gerenciamento.

## Regra para o agente

Toda spec e todo ADR devem declarar **qual conceito da disciplina é exercitado** e **qual evidência será produzida** (experimento reproduzível). Funcionalidade sem conceito associado deve ser questionada.

## Tópicos e onde são exercitados

- **No sistema:** fundamentos e arquitetura (separação em serviços), processos/threads (`Worker` do Vision), modelos de computação (upload síncrono × análise assíncrona), troca de mensagens (RabbitMQ), cliente-servidor (Gateway, Monitoring), suporte de SO (cgroups em YOLO/OCR), consistência e replicação (cache do Climate, consistência eventual do estado da imagem), segurança (perfis `viewer`/`uploader`), tolerância a falhas (InfluxDB ou Vision indisponíveis), middleware, alta disponibilidade e balanceamento (réplicas de Images e Vision), VMs e gerenciamento.
- **Parcialmente no sistema:** comunicação em grupo (pub/sub com Alerts), arquivos distribuídos (MinIO para imagens), sincronização (lock distribuído).
- **Saíram com o pivô (ADR 0008):** Saga com compensações, controle de concorrência de estoque, Payments com falhas injetáveis. Podem voltar como experimento em `labs/`.
- **Em `labs/`:** peer-to-peer (gossip), comunicação em grupo com ordenação, IPC com sockets TCP/UDP, sincronização (Lamport, vetorial, eleição, Cristian/Berkeley), mini-DFS, grade computacional, mini-RPC.

Mapa completo: `docs/mapa-disciplina.md`. Roteiro de fases: `docs/roadmap.md`.
