# ADR 0009: Imagens em volume local atrás de `IImageStorage`

- **Status:** Aceito
- **Data:** 2026-11-28

## Contexto
A especificação (RF-04) pede que as fotos fiquem na VPS, separadas do InfluxDB. O serviço `Images` precisa gravar o arquivo no upload e o `Vision` precisa lê-lo depois, de forma assíncrona. A decisão D2 do roadmap adiou a escolha entre sistema de arquivos e armazenamento de objetos (MinIO) até a resposta do professor sobre a VPS (`docs/perguntas-professor.md`, pergunta 2.1).

**Conceito da disciplina exercitado:** arquivos distribuídos e separação entre dados e metadados (arquivo no volume, metadados no PostgreSQL), com acoplamento de armazenamento isolado atrás de uma porta.

## Decisão
Guardar as imagens em sistema de arquivos, atrás da porta `IImageStorage` (camada Application), com o adapter `LocalFileImageStorage` (Infrastructure).

- O diretório raiz vem de `Images__StoragePath` (`/data/images` no contêiner).
- Em desenvolvimento, o diretório é o volume nomeado `images-data`. Na VPS, será um *bind mount* para um diretório do servidor.
- O `Vision` monta o mesmo caminho como somente leitura.
- O nome do arquivo é gerado no servidor: `yyyy/MM/dd/{id}.{ext}`. O nome enviado pelo cliente é ignorado, o que evita *path traversal*.
- A gravação usa arquivo temporário com `FileMode.CreateNew` e `File.Move` para o nome final, para que o `Vision` nunca leia um arquivo parcial.
- Se a gravação no banco falhar depois de salvar o arquivo, o handler apaga o arquivo. Se a exclusão também falhar, registra `Warning` com a `StorageKey` para limpeza manual.

## Alternativas consideradas
- **`bytea` no PostgreSQL:** rejeitada. A especificação pede arquivos na VPS, e o banco cresceria e encareceria backups.
- **MinIO desde já:** adiada. Adiciona um componente sem necessidade comprovada; a fase 13 reavalia.
- **SFTP ou armazenamento remoto da VPS:** depende da resposta do professor. A porta `IImageStorage` permite trocar o adapter sem mudar a Application.

## Consequências
### Positivas
- Atende RF-04 e funciona na VPS sem infraestrutura extra.
- Troca futura de adapter (MinIO/SFTP) não altera casos de uso.
- Gravação atômica evita leitura parcial pelo consumidor.

### Negativas
- `Images` e `Vision` precisam rodar no mesmo host (ou compartilhar o volume), o que limita a distribuição física. Réplicas em hosts distintos exigem armazenamento compartilhado ou o adapter de objetos.
- Sem replicação do volume: perda do disco perde as imagens. Backup fica a cargo da operação.
- Arquivos órfãos são possíveis se o processo cair entre a gravação do arquivo e a transação; a limpeza é manual.

## Evidência
- Teste de integração `UploadPipelineTests`: upload gera arquivo no volume, linha em `images` e mensagem em `vision.image-uploaded.v1`.
- Validação manual da tarefa 9 da spec `05-images-ingestion`: arquivo presente no volume `images-data`.
- Experimento de upload com broker indisponível: `docs/experimentos/05-images-ingestion.md` (tarefa 12).

## Referências
- Spec: `.kiro/specs/05-images-ingestion/` (requisito 6 e design).
- ADR 0008: pivô para monitoramento agrícola.
