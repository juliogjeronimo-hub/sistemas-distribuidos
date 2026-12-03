# Perguntas ao professor

> **Objetivo:** fechar as decisões que a especificação (`docs/especificacao-monitoramento-agricola.md`, seção 13) deixou em aberto.
> **Como usar:** levar este documento na próxima aula ou enviá-lo por e-mail. Registrar a resposta na coluna **Resposta** e a data. Cada resposta que muda uma suposição gera ajuste na spec indicada e, se for decisão arquitetural, um ADR.
> **Prioridade:** **P1** bloqueia o MVP; **P2** muda o design, mas há uma suposição segura até a resposta; **P3** é detalhe ou pontuação extra.

Até a resposta, vale a coluna **Suposição atual**. Ela já está nas specs.

Na coluna **Resposta**, cada item começa com um status: **Respondida**, **Parcial** (parte confirmada, parte ainda aberta) ou **Pendente**. Valores que ainda serão fornecidos aparecem como placeholders `<ASSIM>`, que devem ser substituídos nas variáveis de ambiente do deploy e nunca no repositório.

## 1. InfluxDB (fonte das temperaturas)

| # | Pri. | Pergunta | Por que importa | Suposição atual | Spec | Resposta |
|---|---|---|---|---|---|---|
| 1.1 | P1 | Qual a versão do InfluxDB (1.x, 2.x ou 3.x)? | Define a linguagem de consulta (InfluxQL, Flux ou SQL) e o endpoint da API | 2.x com Flux | 06 | **Respondida** (print do Data Explorer): InfluxDB 2.x, consulta Flux via `/api/v2/query` |
| 1.2 | P1 | Qual o endereço (host/IP e porta) de acesso? A porta `8086` citada em aula é a definitiva? | Configuração do Climate e regras de firewall | `8086`, a confirmar | 06, 09 | **Pendente**: placeholder `Influx__Url=<INFLUX_URL>` |
| 1.3 | P1 | O InfluxDB é acessível de fora da VPS ou só pela rede interna dela? | Se for só interno, o Climate precisa rodar na VPS; se for externo, dá para testar de casa contra o banco real | só pela rede da VPS | 06, 09 | **Pendente** |
| 1.4 | P1 | Quais são a organização e o bucket (2.x), ou o database e a retention policy (1.x)? | Parâmetros obrigatórios da consulta | `Org`/`Bucket` por configuração | 06 | **Parcial**: bucket `horticultura` (há também `horticultura0`, que não será usado). Organização pendente: placeholder `Influx__Org=<INFLUX_ORG>` |
| 1.5 | P1 | Qual o nome do *measurement*, do campo da temperatura e das tags (ex.: sensor, local)? | Monta a consulta e o filtro por sensor | measurement `temperature`, campo `value`, tag `sensor` | 06 | **Respondida** (print): measurement `measurements`, campo `temperature`. Outros campos: `humidity`, `pressure`, `rssi`. Nenhuma tag nas últimas 24 h. **Muda a suposição; ajustar a spec 06** |
| 1.6 | P1 | Há mais de um sensor ou local? A consulta deve permitir escolher o sensor? | Muda o contrato da API e a tela | um sensor; tag exibida se existir | 06, 08 | **Parcial** (print): sem tags, não há como distinguir sensores; a consulta não terá filtro por sensor. Falta confirmar se há um único dispositivo |
| 1.7 | P1 | Como receberemos a credencial (token ou usuário/senha)? Ela será **somente leitura** e restrita ao bucket? | Segurança (seção 9 da especificação) e forma de autenticação do cliente HTTP | token somente leitura, por variável de ambiente | 06, 09 | **Pendente**: placeholder `Influx__Token=<INFLUX_TOKEN>` |
| 1.8 | P1 | Os timestamps estão em UTC? Se não, em qual fuso? | Associação foto ↔ temperatura e exibição | UTC no banco; tela em `America/Sao_Paulo` | 06, 08 | **Parcial**: o InfluxDB 2.x grava timestamps em epoch (UTC); a interface só exibe no fuso local. Falta confirmar se o relógio do dispositivo que grava está correto |
| 1.9 | P2 | Qual a unidade (°C?) e a precisão dos valores? | Exibição e eventual regra de alarme | °C, decimal | 06 | **Parcial**: unidade °C confirmada; valores observados entre 27 e 29. Precisão não confirmada |
| 1.10 | P2 | O intervalo entre medições é sempre 10 minutos? Há falhas/buracos conhecidos? | Tolerância da associação temporal (padrão 10 min) e tratamento de lacunas | 10 min, com lacunas possíveis | 08 | **Parcial** (print): há lacunas. Na janela de 24 h até 17/11, só aparecem pontos de 16/11 entre ~21h e ~0h. Intervalo nominal não confirmado |
| 1.11 | P2 | Qual o período histórico disponível? Há política de retenção que apaga dados antigos? | Limite do intervalo de consulta (padrão 31 dias) | 31 dias por consulta | 06 | |
| 1.12 | P1 | Quando e em que formato virá a amostra (line protocol, CSV, export do Influx)? | Desenvolvimento local antes da VPS | dados sintéticos até lá | 06 | |
| 1.13 | P3 | Há limite de taxa ou de carga para consultas? Podemos rodar testes de carga contra o banco real? | Experimentos da spec 06 usam o banco local; contra o real, só se permitido | nenhum teste de carga no banco real | 06 | |

## 2. VPS e implantação

| # | Pri. | Pergunta | Por que importa | Suposição atual | Spec | Resposta |
|---|---|---|---|---|---|---|
| 2.1 | P1 | Todos os serviços podem rodar na VPS, ou ela serve só para armazenar as imagens? | Decide se o adapter de arquivos local basta ou se precisamos de MinIO/SFTP (decisão D2 do roadmap) | todos os serviços rodam na VPS | 05, 09 | |
| 2.2 | P1 | Podemos usar Docker e Docker Compose na VPS? Teremos permissão de `sudo` ou de grupo `docker`? | Todo o deploy é por containers | sim | 09 | |
| 2.3 | P1 | Qual o sistema operacional, CPUs, memória e disco disponíveis para o grupo? | YOLO roda em CPU; Keycloak, RabbitMQ e PostgreSQL somam memória. Define limites de `cpus`/`mem_limit` | Linux x64, ≥ 4 GB de RAM | 07, 09 | |
| 2.4 | P1 | A VPS é exclusiva do grupo ou compartilhada com outros grupos? | Conflito de portas, nomes de containers e recursos | compartilhada | 09 | |
| 2.5 | P1 | Como será o acesso: SSH com chave, usuário próprio? | Procedimento de deploy e responsabilidade sobre credenciais | SSH com chave | 09 | |
| 2.6 | P1 | Quais portas podemos expor para a internet? Há firewall gerenciado por vocês? | Só Gateway e Keycloak devem ficar expostos | 80/443 | 09 | |
| 2.7 | P2 | Há domínio ou subdomínio para o projeto? Podemos emitir certificado TLS (Let's Encrypt)? | O emissor do token (`iss`) e o login PKCE dependem de uma URL estável e, fora de `localhost`, de HTTPS | IP público + TLS a definir | 09 | |
| 2.8 | P2 | Em qual diretório da VPS as imagens devem ficar? Há cota de disco? | Caminho do *bind mount* (`Images__StoragePath`) e limite de upload | `/srv/agrolens/images`, sem cota | 05, 09 | |
| 2.9 | P2 | A VPS tem acesso à internet para baixar imagens Docker e o modelo YOLO? | Senão, as imagens precisam ser transferidas manualmente | sim | 07, 09 | |
| 2.10 | P2 | Há backup da VPS? Quem é responsável pelos dados (imagens e banco) após a entrega? | Política de backup e de limpeza | sem backup; dados descartáveis | 09 | |
| 2.11 | P3 | Podemos usar uma segunda máquina/VM (do grupo) para parte dos serviços? | Abre os experimentos de arquitetura física e failover (fase 16) | só a VPS no MVP | 16 | |

## 3. Imagens e horário de captura

| # | Pri. | Pergunta | Por que importa | Suposição atual | Spec | Resposta |
|---|---|---|---|---|---|---|
| 3.1 | P1 | Qual é a fonte oficial do horário da foto: informado pelo usuário, EXIF, ou ambos? | Regra central do cruzamento com as temperaturas | campo do cliente; senão EXIF; senão rejeita | 05 | |
| 3.2 | P2 | Se o cliente informar um horário e o EXIF tiver outro, qual vale? | Conflito de fontes | vale o do cliente; EXIF registrado | 05 | |
| 3.3 | P2 | Podemos usar o horário do upload quando não houver nenhum outro? | A especificação diz para não presumir; confirmar se a rejeição é aceitável | não; responde 400 | 05 | |
| 3.4 | P2 | Quais formatos devem ser aceitos (JPEG, PNG, HEIC de celular)? | HEIC exige decodificador extra | JPEG e PNG | 05 | |
| 3.5 | P2 | Há tamanho máximo de arquivo esperado? | Limite de upload e de disco | 10 MB | 05 | |
| 3.6 | P3 | O envio será feito de celular, de navegador no computador, ou pelo Postman na demonstração? | Ajuste da tela de envio (câmera do celular) | navegador e Postman | 08 | |
| 3.7 | P3 | Imagens podem ser apagadas ou corrigidas depois do envio? | A especificação não prevê; hoje fica fora do escopo | não | 05 | |

## 4. YOLO (detecção de objetos)

| # | Pri. | Pergunta | Por que importa | Suposição atual | Spec | Resposta |
|---|---|---|---|---|---|---|
| 4.1 | P1 | Quais são exatamente os três ou quatro objetos de interesse? | Lista de classes do filtro (`Vision__Classes`) | `cup`, `potted plant` e `vase` (COCO). `vase` entrou pela medição do vaso de concreto (`image2.jpg`: `vase` 0,85, `potted plant` 0,38) | 07 | |
| 4.2 | P1 | Quais objetos foram proibidos? (trecho do áudio inaudível) | Evitar usar uma classe vetada | nenhum, a confirmar | 07 | |
| 4.3 | P2 | O "modelo disponível" citado em aula é um arquivo específico fornecido pelo senhor, ou podemos usar qualquer YOLO pré-treinado no COCO (80 classes)? | Escolha do modelo e da conversão para ONNX | YOLO COCO pré-treinado, versão *nano*, exportado para ONNX | 07 | |
| 4.4 | P2 | Podemos implementar o processamento em C# (ONNX Runtime) em vez de Python? | O grupo decidiu por C# (D1); confirmar que não há exigência de linguagem | permitido (a especificação cita Python e C#) | 07 | |
| 4.5 | P2 | As detecções devem ser mostradas desenhadas sobre a foto ou basta listar classe e confiança? | Escopo da tela | caixas desenhadas + lista | 08 | |
| 4.6 | P3 | Há um limiar mínimo de confiança esperado? | Filtro de detecções | 0,25 | 07 | |

## 5. Tesseract (OCR)

| # | Pri. | Pergunta | Por que importa | Suposição atual | Spec | Resposta |
|---|---|---|---|---|---|---|
| 5.1 | P2 | O OCR deve rodar na imagem inteira ou só nas regiões detectadas pelo YOLO (ex.: rótulo da caneca)? | Muda o pipeline e a qualidade do texto | imagem inteira | 07 | |
| 5.2 | P2 | Quais idiomas devemos configurar (português, inglês)? | Pacotes de idioma do Tesseract | `por+eng` | 07 | |
| 5.3 | P3 | O texto reconhecido tem algum uso além de ser exibido (ex.: disparar alarme)? | Liga a 07 à fase 10 | só exibição no MVP | 07, 10 | |

## 6. Consulta e associação temporal

| # | Pri. | Pergunta | Por que importa | Suposição atual | Spec | Resposta |
|---|---|---|---|---|---|---|
| 6.1 | P1 | Basta listar lado a lado as temperaturas e as fotos do intervalo, ou cada foto deve ser ligada à medição mais próxima? | Regra de associação da consulta | as duas coisas: lista completa + medição mais próxima por foto | 08 | |
| 6.2 | P2 | Se não houver medição perto da foto (ex.: lacuna de 1 h), o que mostrar? | Tolerância da associação | sem medição associada fora de ±10 min | 08 | |
| 6.3 | P2 | Há limite de intervalo de consulta esperado (um dia, uma semana, um mês)? | Desempenho da consulta | até 31 dias | 06, 08 | |
| 6.4 | P2 | A consulta deve mostrar fotos ainda pendentes de processamento? (a especificação sugere que sim) | Confirmar o comportamento | sim, com o estado | 08 | |
| 6.5 | P3 | É desejável um gráfico das temperaturas, ou tabela basta? | Escopo da tela | tabela + gráfico simples | 08 | |

## 7. Autenticação e perfis

| # | Pri. | Pergunta | Por que importa | Suposição atual | Spec | Resposta |
|---|---|---|---|---|---|---|
| 7.1 | P2 | Keycloak é aceito como solução de autenticação? (já implementado pelo grupo) | Evita refazer a autenticação | aceito | 04 | |
| 7.2 | P2 | Haverá só os perfis "envio" e "consulta", ou também um administrador? Se houver, o que ele faz? | Papéis do realm e policies | `viewer`, `uploader`; `admin` reservado | 04 | |
| 7.3 | P2 | Um mesmo usuário pode ter os dois perfis? | Configuração de usuários | sim | 04 | |
| 7.4 | P2 | Quem cria os usuários na demonstração: o grupo, ou o senhor quer criar os seus? Auto-cadastro é aceitável? | Auto-cadastro aberto dá leitura a qualquer pessoa | grupo cria; auto-cadastro desligado | 04 | |
| 7.5 | P3 | Há exigência de tempo de expiração do token? (300 s foi o exemplo de outro grupo) | Configuração do realm | 300 s + refresh | 04 | |

## 8. Arquitetura e comunicação

| # | Pri. | Pergunta | Por que importa | Suposição atual | Spec | Resposta |
|---|---|---|---|---|---|---|
| 8.1 | P2 | Quantos serviços separados são esperados? A divisão Gateway, Images, Vision, Climate e Monitoring atende? | Avaliação da arquitetura distribuída | 5 serviços + Keycloak, RabbitMQ, PostgreSQL | roadmap | |
| 8.2 | P2 | O uso de fila (RabbitMQ) para o processamento é bem-vindo, ou o senhor prefere algo mais simples? | Já está na stack e nas specs | RabbitMQ | 05, 07 | |
| 8.3 | P2 | Há banco obrigatório para metadados, ou podemos usar PostgreSQL (um por serviço)? | Já está na stack | PostgreSQL | 05, 07 | |
| 8.4 | P3 | Grafana/Prometheus contam como diferencial na avaliação? | Já existem; decidir se entram na demonstração | entram como opcional | — | |

## 9. Alarmes (pontuação extra)

| # | Pri. | Pergunta | Por que importa | Suposição atual | Spec | Resposta |
|---|---|---|---|---|---|---|
| 9.1 | P3 | Qual condição deve disparar o alarme: temperatura fora de faixa, objeto detectado, texto reconhecido ou combinação? | Regra do serviço Alerts | temperatura fora de faixa por N minutos ou objeto específico | 10 | |
| 9.2 | P3 | Quais limites de temperatura usar? | Parâmetros da regra | configuráveis | 10 | |
| 9.3 | P3 | Quando avaliar: a cada nova medição, após processar uma foto, ou durante a consulta? | O InfluxDB não avisa novas medições; avaliar a cada medição exige consulta periódica (*polling*) | *polling* periódico + evento de análise | 10 | |
| 9.4 | P3 | Como apresentar o alarme: registro na tela, e-mail, outra notificação? | Canal de saída | registro na aplicação | 10 | |
| 9.5 | P3 | Como o senhor espera que o alarme seja demonstrado? | Roteiro da demonstração | forçar uma condição com dados de teste | 10 | |

## 10. Entrega e avaliação

| # | Pri. | Pergunta | Por que importa | Suposição atual | Spec | Resposta |
|---|---|---|---|---|---|---|
| 10.1 | P1 | Qual a data de entrega e há entregas parciais? | Ordem e corte das fases | — | roadmap | |
| 10.2 | P2 | O que deve ser entregue: repositório, documentação, diagrama, vídeo, demonstração presencial? | Esforço de documentação e ensaio | repositório + demonstração | — | |
| 10.3 | P2 | A demonstração deve rodar na VPS ou pode ser local, com a VPS como prova adicional? | Plano B se a VPS falhar no dia | VPS, com ensaio local | 09 | |
| 10.4 | P2 | O repositório pode ser público? (credenciais nunca vão para o repositório, mas o código mostra a estrutura de acesso) | Visibilidade do GitHub | privado até a entrega | — | |
| 10.5 | P3 | Quais critérios pesam mais na nota (arquitetura, segurança, integração, interface, documentação)? | Priorização do tempo restante | arquitetura e integração (fala do professor) | roadmap | |

## Registro

| Data | Canal (aula/e-mail) | Perguntas respondidas | Specs ajustadas |
|---|---|---|---|
| 2026-11-26 | Print do Data Explorer do InfluxDB + respostas do grupo | 1.1, 1.5 (respondidas); 1.4, 1.6, 1.8, 1.9, 1.10 (parciais) | nenhuma ainda; 06 precisa de ajuste (bucket, measurement, campo, sem tag `sensor`) |
