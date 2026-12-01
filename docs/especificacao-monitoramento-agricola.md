# Sistema Distribuído de Monitoramento Agrícola

## Especificação consolidada do trabalho --- versão inicial

> **Status:** documento inicial, consolidado a partir do briefing e das
> duas transcrições de aula recebidas.\
> **Observação:** alguns detalhes do áudio estão corrompidos ou
> incompletos. Onde não há confirmação explícita, o item está
> identificado como hipótese, decisão pendente ou recomendação --- não
> como exigência definitiva.

## 1. Visão geral

O trabalho consiste em desenvolver um **sistema distribuído de
monitoramento**, com cenário de aplicação agrícola, que integra:

1.  **Dados ambientais de temperatura**, já coletados periodicamente e
    armazenados em um InfluxDB mantido pelo professor.
2.  **Imagens enviadas por usuários autorizados**, armazenadas em
    arquivos na VPS disponibilizada para o projeto.
3.  **Processamento automático de imagens**, usando YOLO para detectar
    objetos de interesse e Tesseract para reconhecer textos presentes na
    imagem.
4.  **Uma aplicação cliente de consulta**, na qual um usuário com perfil
    de leitura informa um intervalo de data e hora e visualiza as
    temperaturas, as fotos correspondentes e os resultados do
    processamento.

O objetivo principal não é desenvolver novos modelos de inteligência
artificial nem construir uma infraestrutura de sensores. O foco é
demonstrar **arquitetura distribuída, comunicação entre serviços,
autenticação, integração com sistemas externos, processamento assíncrono
e persistência dos dados necessários**.

## 2. Cenário de uso

O cenário discutido em aula pode ser entendido da seguinte forma:

-   Um ambiente agrícola possui sensores que enviam medições de
    temperatura ao InfluxDB em intervalos regulares --- o briefing
    inicial informa uma medição a cada 10 minutos.
-   Uma pessoa autorizada tira ou seleciona uma foto e a envia ao
    sistema.
-   O sistema registra a imagem e seus metadados, principalmente a data
    e a hora em que a foto foi capturada.
-   Um serviço executa o processamento da imagem sem exigir que o
    usuário aguarde a análise na própria requisição de envio.
-   O YOLO procura objetos definidos para o projeto. Nas transcrições, o
    professor cita como exemplos **vaso de planta** e **copo/caneca**.
    Também comenta que alguns objetos não devem ser usados, mas o trecho
    está pouco claro; a lista final deve ser confirmada.
-   O Tesseract tenta reconhecer texto visível na imagem, por exemplo,
    um rótulo associado a um objeto.
-   Um usuário cliente consulta um período e recebe as medições de
    temperatura e as imagens registradas naquele intervalo, acompanhadas
    dos metadados e dos resultados do YOLO/OCR.

### Exemplo ilustrativo

Uma pessoa autorizada envia uma foto às 14h23. O sistema salva a imagem
e registra seu horário de captura. O serviço de visão computacional
identifica, por exemplo, uma caneca e o OCR encontra o texto de seu
rótulo. Mais tarde, um cliente consulta o intervalo entre 14h00 e 15h00
e visualiza as temperaturas registradas nesse período, além da foto das
14h23 e dos resultados da análise.

A associação entre temperatura e foto deve ser feita pelo **tempo**, e
não pela suposição de que cada imagem corresponde exatamente a uma
medição. Como as temperaturas chegam em intervalos regulares e as fotos
podem ser enviadas em horários arbitrários, a regra de associação
precisa ser definida (por exemplo, exibir todas as medições do intervalo
e todas as fotos do intervalo, ou associar cada foto à medição temporal
mais próxima).

## 3. Requisitos funcionais

### RF-01 --- Autenticação

O sistema deve autenticar os usuários antes de permitir o acesso às
funcionalidades protegidas.

-   É possível utilizar JWT (JSON Web Token).
-   A autenticação pode ser implementada por um serviço próprio ou por
    uma solução como Keycloak.
-   A transcrição mostra um exemplo apresentado por outro grupo com
    Keycloak, Docker, emissão de token e respostas HTTP `401` quando a
    chamada é feita sem token. Isso foi apresentado como exemplo de
    implementação, não como obrigação de usar Keycloak.
-   O tempo de expiração do token deve ser configurado. O valor de 300
    segundos mencionado no áudio refere-se ao exemplo demonstrado por um
    aluno e **não foi confirmado como regra do trabalho**.

### RF-02 --- Perfis e autorização

Devem existir, no mínimo, dois níveis de permissão:

  -----------------------------------------------------------------------
  Perfil                              Permissões esperadas
  ----------------------------------- -----------------------------------
  Usuário responsável pelo envio      Autenticar-se e enviar imagens para
                                      processamento

  Cliente/consultor                   Consultar temperaturas, fotos,
                                      metadados e resultados; não pode
                                      enviar imagens nem alterar dados
  -----------------------------------------------------------------------

A restrição deve ser aplicada no **backend**, e não apenas escondendo
botões na interface. Uma chamada sem credencial válida deve ser
recusada; uma chamada autenticada, mas sem permissão para determinada
operação, também deve ser recusada.

O áudio reforça que o cliente final tem acesso limitado e não pode
escrever no sistema.

### RF-03 --- Envio de imagens

Um usuário autorizado deve conseguir enviar uma imagem ao sistema.

No recebimento, o backend deve:

1.  Validar a autenticação e a permissão de envio.
2.  Receber o arquivo.
3.  Registrar os metadados da imagem.
4.  Armazenar o arquivo na VPS, em local separado do InfluxDB.
5.  Acionar ou enfileirar o processamento da imagem.

**Metadados mínimos:**

-   Identificador único da imagem.
-   Data e hora da captura.
-   Data e hora do recebimento no sistema (recomendado).
-   Nome ou caminho/identificador do arquivo armazenado.
-   Estado do processamento (pendente, processando, concluído ou
    falhou).

A data/hora de captura é essencial para cruzar a foto com as
temperaturas. É importante distinguir o horário em que a foto foi tirada
do horário em que ela chegou ao servidor. Se o cliente enviar uma foto
antiga, os dois horários serão diferentes.

**Ponto a confirmar:** como o horário de captura será obtido e validado
--- informado pelo dispositivo/cliente, extraído dos metadados EXIF ou
ambos. Não se deve presumir que o horário de upload seja o horário da
captura.

### RF-04 --- Armazenamento das imagens e metadados

As imagens devem ser guardadas como arquivos na VPS, sem tentar
armazenar o conteúdo binário da foto dentro do InfluxDB.

Além dos arquivos, o sistema precisa persistir os metadados e os
resultados da análise em algum armazenamento consultável. A transcrição
sugere que não é necessário criar um banco complexo para as fotos, mas
deixa claro que é preciso guardar pelo menos os metadados que permitam
localizar a imagem e identificar seu horário.

**Recomendação de implementação:** utilizar um banco relacional simples
(por exemplo, PostgreSQL ou SQLite, conforme as restrições de
implantação) para metadados, usuários e resultados; manter os arquivos
em diretório próprio na VPS. A tecnologia específica não foi determinada
pelo professor.

### RF-05 --- Processamento automático com YOLO

Após o envio, um serviço deve processar a imagem usando um modelo YOLO
já treinado e disponível.

-   Não é necessário treinar um modelo do zero.
-   O professor indicou que o modelo disponível reconhece um conjunto
    amplo de classes (a transcrição menciona 80 objetos).
-   O grupo deverá selecionar e verificar as classes de interesse
    suportadas pelo modelo.
-   Os exemplos mais claros da transcrição são vaso de planta e
    copo/caneca.
-   O resultado deve registrar quais objetos foram detectados e, se
    possível, suas classes, confiança e coordenadas (*bounding boxes*).

O professor deixou claro que a classificação não precisa ser perfeita. A
avaliação está mais concentrada na integração e na arquitetura do que na
precisão do modelo.

### RF-06 --- Reconhecimento de texto com Tesseract

Depois da etapa do YOLO, a imagem também deve ser submetida ao
Tesseract, uma ferramenta de OCR (*Optical Character Recognition*).

O objetivo é identificar texto presente na imagem, como palavras ou
rótulos. O texto reconhecido deve ser armazenado e disponibilizado na
consulta.

É recomendável guardar também o idioma/configuração utilizada e o estado
da execução, caso isso ajude a depurar resultados.

### RF-07 --- Consulta de temperaturas no InfluxDB

O backend deve consultar o InfluxDB disponibilizado pelo professor.

-   O InfluxDB já existe e recebe as medições.
-   O grupo **não precisa criar sensores, produzir as medições nem
    escrever dados nesse banco**.
-   O professor fornecerá o endereço/rota de acesso e uma amostra dos
    dados.
-   A amostra deve permitir desenvolver e testar a aplicação antes da
    implantação na VPS.
-   Na implantação, o sistema deverá conseguir consultar o InfluxDB
    real, respeitando as credenciais e configurações fornecidas.

O briefing menciona medições a cada 10 minutos. A transcrição confirma
que o grupo deve aprender a acessar e consultar o banco, mas não fornece
o esquema completo dos dados nem a consulta exata.

**Informações que precisam ser obtidas com o professor:**

-   URL/host e porta do serviço.
-   Organização, bucket e demais parâmetros exigidos pela versão do
    InfluxDB.
-   Token/credenciais e permissões de leitura.
-   Nome da medição (*measurement*), campos e tags disponíveis.
-   Fuso horário e formato dos timestamps.
-   Intervalo histórico disponível e formato da amostra.

A porta `8086` foi mencionada no áudio como porta do InfluxDB. Deve ser
tratada como indicação a confirmar na configuração real, não como
garantia de que o serviço estará acessível externamente nessa porta.

### RF-08 --- Consulta integrada pelo cliente

O cliente deve conseguir informar:

-   Data/hora inicial.
-   Data/hora final.

A aplicação deve apresentar, para o período:

-   As medições de temperatura retornadas pelo InfluxDB.
-   As fotos cuja data/hora de captura esteja dentro do período.
-   Os resultados de detecção do YOLO.
-   O texto reconhecido pelo Tesseract.
-   Quando pertinente, a situação do processamento da imagem.

Uma interface simples, com listagem e detalhes, atende ao requisito
descrito. **Grafana não é obrigatório**. O professor comenta que painéis
e ferramentas como Grafana podem tornar a solução mais profissional, mas
não são necessários para cumprir o escopo mínimo.

## 4. Requisito opcional --- Sistema de alarmes

O alarme é um diferencial para obter pontuação extra, não parte
obrigatória do escopo mínimo.

A ideia mencionada é disparar um alerta quando uma condição previamente
definida ocorrer. O áudio sugere a possibilidade de um evento
relacionado a uma foto ou a uma condição ambiental, mas não define a
regra.

Exemplos possíveis, sujeitos à aprovação do professor:

-   Temperatura acima ou abaixo de um limite durante determinado
    período.
-   Detecção de um objeto específico em uma imagem.
-   Presença de determinado texto reconhecido pelo OCR.
-   Combinação de temperatura e resultado da análise de imagem.

Antes de implementar, definir:

1.  Qual condição dispara o alarme.
2.  Se o alarme é avaliado na chegada de uma medição, após o
    processamento de uma imagem ou durante uma consulta.
3.  Como o alerta será apresentado (registro na aplicação, notificação,
    e-mail etc.).
4.  Como evitar alertas duplicados.

## 5. Arquitetura lógica sugerida

O professor enfatiza que o grupo deve trabalhar com **vários serviços**,
em vez de concentrar toda a responsabilidade em um único bloco. A
divisão abaixo é uma proposta coerente com as falas; os limites exatos
dos serviços podem ser ajustados pelo grupo.

``` text
                  ┌──────────────────────────┐
                  │       Cliente Web        │
                  │ Consulta por período     │
                  └────────────┬─────────────┘
                               │ HTTPS + JWT
                               ▼
┌──────────────────┐   ┌──────────────────────────┐
│ Usuário de envio │──▶│ API / Serviço de acesso  │
│                  │   │ Autenticação e autorização│
└──────────────────┘   └────────────┬─────────────┘
                                    │
                  ┌─────────────────┼──────────────────┐
                  │                 │                  │
                  ▼                 ▼                  ▼
          ┌──────────────┐  ┌───────────────┐  ┌────────────────┐
          │ Serviço de   │  │ Serviço de    │  │ Serviço de     │
          │ imagens      │  │ consulta      │  │ alarmes        │
          └──────┬───────┘  └──────┬────────┘  └────────────────┘
                 │                 │
       ┌─────────┴────────┐        ├───────────────┐
       ▼                  ▼        ▼               ▼
┌─────────────┐  ┌────────────────┐  ┌──────────────────┐
│ Arquivos na │  │ Metadados e    │  │ InfluxDB do      │
│ VPS         │  │ resultados     │  │ professor       │
└─────────────┘  └───────┬────────┘  └──────────────────┘
                         │
                         ▼
                 ┌─────────────────┐
                 │ Processador de  │
                 │ imagens         │
                 └───────┬─────────┘
                         │
                  ┌──────┴──────┐
                  ▼             ▼
             ┌────────┐   ┌────────────┐
             │ YOLO   │   │ Tesseract  │
             └────────┘   └────────────┘
```

### Serviços e responsabilidades

  -----------------------------------------------------------------------
  Serviço/componente                  Responsabilidade
  ----------------------------------- -----------------------------------
  Autenticação/autorização            Validar credenciais, emitir/validar
                                      JWT e aplicar perfis de acesso

  API de imagens                      Receber uploads autorizados,
                                      validar arquivos, registrar
                                      metadados e salvar imagens

  Processador de imagens              Executar YOLO e Tesseract em
                                      segundo plano e persistir
                                      resultados

  Serviço de consulta                 Consultar o InfluxDB, recuperar
                                      fotos/metadados e montar a resposta
                                      integrada

  Cliente web/mobile                  Permitir login e consulta por
                                      intervalo de data/hora

  Serviço de alarmes (opcional)       Avaliar condições e
                                      registrar/disparar alertas
  -----------------------------------------------------------------------

Os componentes podem estar hospedados na mesma VPS durante a
demonstração. "Distribuído" não significa necessariamente que cada
serviço precise estar em uma máquina física diferente; significa que as
responsabilidades são separadas e se comunicam por interfaces definidas.
A implantação e a comunicação entre serviços devem, contudo, ser
demonstráveis.

## 6. Fluxos principais

### 6.1 Login

1.  O usuário envia suas credenciais.
2.  O serviço de autenticação valida as credenciais.
3.  Se forem válidas, retorna um JWT com a identidade e/ou perfil do
    usuário.
4.  O cliente utiliza o token nas chamadas protegidas.
5.  Sem token válido, a API responde com `401 Unauthorized`.
6.  Com token válido, mas sem permissão para a operação, a API responde
    com `403 Forbidden`.

### 6.2 Envio e processamento de uma foto

1.  O usuário de envio autentica-se.
2.  Envia a foto com a data/hora de captura, ou o sistema obtém esse
    dado de uma fonte definida.
3.  A API valida o perfil e o arquivo.
4.  A imagem é salva no armazenamento de arquivos da VPS.
5.  O sistema grava os metadados com um identificador único e marca o
    processamento como pendente.
6.  O processamento é iniciado em segundo plano (por fila ou mecanismo
    equivalente).
7.  O YOLO detecta as classes de interesse.
8.  O Tesseract executa o OCR.
9.  Os resultados são associados ao identificador da imagem e
    persistidos.
10. O status passa para concluído ou falhou.

A requisição de upload não deve depender de o processamento completo
terminar para responder ao usuário. O processamento em segundo plano é
uma forma de manter o envio independente de tarefas potencialmente
demoradas.

### 6.3 Consulta por período

1.  O cliente autentica-se com um perfil de consulta.
2.  Informa data/hora inicial e final.
3.  O backend valida o intervalo.
4.  O backend consulta o InfluxDB para obter as temperaturas do período.
5.  O backend consulta seu armazenamento de metadados para localizar
    fotos capturadas no mesmo período.
6.  Recupera os resultados de YOLO e Tesseract disponíveis.
7.  Retorna os dados organizados temporalmente.
8.  O cliente apresenta as temperaturas e as fotos/resultados
    correspondentes.

Se uma imagem ainda estiver sendo processada, a consulta deve poder
mostrar seu estado como pendente/processando, em vez de simplesmente
omiti-la.

## 7. Persistência: o que vai em cada lugar

  -------------------------------------------------------------------------
  Informação              Local recomendado         Observação
  ----------------------- ------------------------- -----------------------
  Temperaturas            InfluxDB do professor     Somente leitura pelo
                                                    projeto

  Arquivos de imagem      Diretório/armazenamento   Não armazenar as
                          de arquivos na VPS        imagens no InfluxDB

  Metadados das imagens   Banco da aplicação        Inclui horário de
                                                    captura e caminho do
                                                    arquivo

  Detecções YOLO          Banco da aplicação        Associadas ao ID da
                                                    imagem

  Texto do Tesseract      Banco da aplicação        Associado ao ID da
                                                    imagem

  Usuários, perfis e      Serviço/provedor de       Pode ser gerenciado por
  permissões              autenticação              Keycloak ou pela
                                                    própria aplicação

  Alarmes                 Banco da aplicação (se    Histórico de eventos e
                          implementado)             estado do alerta
  -------------------------------------------------------------------------

### Modelo mínimo de dados sugerido

**Imagem** - `id` - `file_path` ou `storage_key` - `captured_at` -
`uploaded_at` - `processing_status` - `processing_error` (opcional)

**Detecção** - `id` - `image_id` - `class_name` - `confidence` -
`bounding_box` (opcional, mas útil)

**Resultado OCR** - `id` - `image_id` - `recognized_text` - `created_at`

**Usuário/perfil** - Gerenciado pelo provedor de identidade ou pela
aplicação, conforme a solução escolhida.

Esses nomes são ilustrativos; o grupo pode adotar outro padrão.

## 8. Tecnologias mencionadas ou compatíveis

  -----------------------------------------------------------------------
  Finalidade                          Tecnologia
  ----------------------------------- -----------------------------------
  Banco de séries temporais           InfluxDB (fornecido pelo professor)

  Detecção de objetos                 YOLO pré-treinado

  OCR                                 Tesseract

  Autenticação                        JWT; Keycloak é uma alternativa
                                      demonstrada em aula

  Serviço de processamento            Python, C# ou outra linguagem

  Armazenamento de fotos              Sistema de arquivos/armazenamento
                                      na VPS

  Testes de API                       Postman

  Contêineres                         Docker, mencionado na demonstração
                                      de outro grupo

  Visualização                        Interface web simples; Grafana é
                                      opcional/não obrigatório
  -----------------------------------------------------------------------

Não há, até o momento, uma linguagem obrigatória confirmada. O professor
cita Python e C# como possibilidades para o serviço de processamento.

## 9. Infraestrutura e acesso à VPS

O professor informou que disponibilizará uma VPS e os dados necessários
para acesso ao InfluxDB. O áudio menciona a porta `8086`, usualmente
associada ao InfluxDB, mas os dados definitivos de conexão ainda
precisam ser fornecidos.

Cuidados importantes:

-   Não compartilhar senhas ou tokens em código-fonte, prints,
    repositórios ou documentação pública.
-   Guardar segredos em variáveis de ambiente ou mecanismo equivalente.
-   Restringir as permissões do token do InfluxDB ao necessário para
    leitura.
-   Não expor desnecessariamente portas internas dos serviços.
-   Proteger o endpoint de upload com autenticação e validação de
    arquivos.
-   Definir limites de tamanho e tipos de arquivo aceitos.
-   Separar o armazenamento das imagens dos dados do InfluxDB.
-   Testar localmente com a amostra antes de depender da VPS.

A transcrição menciona que o ambiente do professor já sofreu acesso
indevido anteriormente. Portanto, segurança de credenciais, permissões
mínimas e exposição controlada dos serviços são especialmente
importantes.

## 10. O que não faz parte do escopo obrigatório

Com base no briefing e nas falas do professor, não é necessário:

-   Treinar uma rede neural ou modelo YOLO do zero.
-   Garantir precisão perfeita na classificação dos objetos.
-   Criar sensores físicos.
-   Implementar o envio periódico de temperaturas.
-   Inserir ou alterar medições no InfluxDB do professor.
-   Construir um painel Grafana.
-   Desenvolver uma interface visual complexa.
-   Implementar o sistema de alarmes para cumprir o escopo mínimo.

O sistema precisa, porém, conseguir consultar os dados existentes e
integrar os resultados de imagem com as temperaturas.

## 11. Plano de implementação sugerido

Uma sequência de desenvolvimento que reduz riscos:

### Etapa 1 --- Entender e validar os dados externos

-   Obter a amostra do InfluxDB.
-   Identificar versão, estrutura, campos, tags, timestamps e fuso
    horário.
-   Fazer uma consulta simples localmente.
-   Confirmar como será o acesso à VPS e ao InfluxDB na implantação.

**Critério de conclusão:** um pequeno programa consegue consultar e
exibir temperaturas da amostra.

### Etapa 2 --- Definir serviços e contratos

-   Escolher quais serviços serão separados.
-   Definir endpoints HTTP e formatos JSON.
-   Definir como os serviços se autenticam/comunicam.
-   Definir o modelo de metadados da imagem.

**Critério de conclusão:** documentação mínima das rotas e
responsabilidades.

### Etapa 3 --- Autenticação e permissões

-   Implementar login e emissão/validação de JWT, ou integrar Keycloak.
-   Criar os perfis de envio e consulta.
-   Proteger as rotas.
-   Testar `401` sem token e `403` sem permissão.

**Critério de conclusão:** o cliente consulta, mas não consegue enviar
ou alterar dados.

### Etapa 4 --- Upload e armazenamento

-   Implementar endpoint de upload.
-   Validar arquivo e permissão.
-   Salvar a imagem na VPS ou em ambiente local equivalente.
-   Persistir metadados e horários.

**Critério de conclusão:** uma imagem enviada pode ser localizada
posteriormente pelo horário de captura.

### Etapa 5 --- YOLO e Tesseract

-   Instalar e executar o YOLO pré-treinado.
-   Confirmar as classes de interesse.
-   Executar o Tesseract na imagem.
-   Persistir os resultados.
-   Registrar erros e estados do processamento.

**Critério de conclusão:** uma imagem enviada gera resultados
consultáveis de detecção e OCR.

### Etapa 6 --- Consulta integrada

-   Implementar filtro por data/hora.
-   Consultar temperaturas no InfluxDB.
-   Buscar imagens e resultados no banco da aplicação.
-   Devolver os dados em uma resposta integrada.
-   Criar uma tela simples para exibir a consulta.

**Critério de conclusão:** o cliente seleciona um período e visualiza
temperaturas, fotos e análises correspondentes.

### Etapa 7 --- Implantação e demonstração

-   Configurar os serviços na VPS.
-   Configurar variáveis de ambiente e segredos.
-   Testar a comunicação entre os serviços.
-   Demonstrar os perfis de acesso.
-   Demonstrar upload, processamento e consulta.
-   Se houver tempo, implementar alarmes como diferencial.

## 12. Critérios de aceite para a entrega mínima

A solução pode ser considerada funcional quando demonstrar todos os
pontos abaixo:

-   [ ] Usuário consegue autenticar-se.
-   [ ] Existem perfis com permissões diferentes.
-   [ ] Cliente sem permissão não consegue enviar imagens nem alterar
    dados.
-   [ ] Usuário autorizado consegue enviar uma foto.
-   [ ] A foto é armazenada na VPS ou ambiente de implantação definido.
-   [ ] O horário de captura é registrado e pode ser consultado.
-   [ ] O YOLO é executado sobre a imagem.
-   [ ] O Tesseract é executado sobre a imagem.
-   [ ] Os resultados das análises ficam associados à imagem.
-   [ ] O backend consulta o InfluxDB fornecido pelo professor.
-   [ ] O cliente consegue consultar um intervalo de data/hora.
-   [ ] A resposta apresenta temperaturas e fotos do período.
-   [ ] A aplicação apresenta os resultados do processamento, inclusive
    quando ainda estiver pendente.
-   [ ] A integração funciona com a amostra local e, na implantação, com
    o ambiente disponibilizado pelo professor.

## 13. Dúvidas e decisões a confirmar com o professor

Os áudios não permitem fechar com segurança os pontos abaixo. Vale
confirmar antes de tomar decisões que afetem a arquitetura:

1.  **Classes YOLO:** quais são exatamente os três ou quatro objetos
    desejados? Os exemplos mais claros são vaso de planta e copo/caneca.
    Quais objetos foram explicitamente proibidos?
2.  **Horário da foto:** o timestamp deve vir do EXIF, ser informado
    pelo usuário ou pode ser gerado no upload? Qual fonte será
    considerada oficial?
3.  **Associação temporal:** basta listar lado a lado todas as
    temperaturas e fotos do intervalo, ou cada foto deve ser associada à
    medição mais próxima?
4.  **Banco de metadados:** o professor exige algum banco específico ou
    o grupo pode escolher?
5.  **Arquitetura distribuída:** quantos serviços separados são
    esperados? Há exigência de microsserviços independentes ou basta
    separar responsabilidades e processos?
6.  **Mensageria:** é necessário usar fila (RabbitMQ, Kafka etc.) ou um
    processamento em segundo plano mais simples atende?
7.  **Autenticação:** JWT implementado pelo grupo é suficiente? Keycloak
    é permitido/recomendado, mas não parece obrigatório.
8.  **Perfis:** haverá somente usuário de envio e cliente de consulta,
    ou também um administrador?
9.  **InfluxDB:** qual versão, URL, porta, bucket, organização, token e
    esquema de dados serão fornecidos?
10. **Implantação:** todos os serviços precisam rodar na VPS do
    professor ou parte deles pode rodar em outra máquina/contêiner?
11. **Alarmes:** qual regra de alerta gera pontuação extra e como o
    professor espera que o alerta seja demonstrado?
12. **Entrega:** haverá exigência de documentação, diagrama,
    repositório, vídeo ou demonstração presencial?

## 14. Resumo executivo

Em termos práticos, o grupo precisa construir uma aplicação com serviços
separados que:

1.  Autentica usuários e controla o que cada perfil pode fazer.
2.  Permite que um usuário autorizado envie fotos.
3.  Armazena as imagens na VPS e registra o horário de captura.
4.  Processa cada imagem em segundo plano com YOLO e Tesseract.
5.  Consulta, em modo de leitura, as temperaturas já armazenadas no
    InfluxDB do professor.
6.  Permite que um cliente escolha um período e visualize, de forma
    integrada, as temperaturas, as fotos e as informações extraídas.
7.  Opcionalmente, dispara alarmes para condições definidas pelo grupo e
    aprovadas pelo professor.

**A prioridade deve ser fazer o fluxo completo funcionar de ponta a
ponta.** Uma interface simples e modelos de IA pré-treinados são
suficientes; a qualidade da arquitetura, a separação dos serviços, a
segurança e a integração entre os componentes são o centro do trabalho.
