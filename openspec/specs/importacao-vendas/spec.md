# importacao-vendas Specification

## Purpose

Permitir preparar e importar uma carteira histórica de vendas por arquivo padronizado,
com conferência explícita, rastreabilidade e proteção contra gravações parciais ou duplicadas.

## Requirements

### Requirement: Modelo padronizado separado do original

A ferramenta SHALL gerar modelo XLSX vazio versionado e instruções de preparação
manual das quatro abas originais, com identificação separada, contratos, parcelas,
recebimentos, alocações e referência à origem. SHALL ler somente o formato padronizado,
sem modificar ou interpretar automaticamente texto livre e cores do original.

#### Scenario: Gerar e conferir o modelo
- **WHEN** solicitar o modelo num destino novo
- **THEN** SHALL produzir estrutura vazia utilizável, com versão e tipos documentados, sem registros reais
- **AND** SHALL não sobrescrever arquivo existente ou abrir/modificar a planilha original

#### Scenario: Receber formato original em vez do modelo
- **WHEN** fornecer o XLSX heterogêneo original ou versão/cabeçalhos incompatíveis
- **THEN** SHALL recusar a importação com diagnóstico de formato, sem adaptar silenciosamente a fonte

### Requirement: Identidade e proveniência conferidas

Cada venda, parcela e recebimento SHALL ter chave de origem explícita e vínculos
verificáveis. Preparação SHALL usar bloco e reinício de PC como orientação e resolver
reaparições entre blocos/abas antes da carga. Nomes, CPF e datas SHALL não funcionar
como chaves únicas ou autorizar união automática de contratos.

#### Scenario: Separar contratos de cliente repetido
- **WHEN** duas vendas conferidas tiverem mesmo nome/data e reinício de PC
- **THEN** SHALL aceitar identidades distintas e preservar suas parcelas sem fusão

#### Scenario: Duplicidade ainda não resolvida
- **WHEN** houver chave repetida, origem duplicada ou possível repetição entre abas sem decisão explícita
- **THEN** SHALL bloquear todo o lote e identificar as coordenadas/códigos de pendência sem gravar

#### Scenario: Conferir cobertura declarada
- **WHEN** o lote declarar inclusão, duplicata conferida ou linha não financeira nas quatro abas
- **THEN** SHALL conferir referências e contagens declaradas sem omitir linhas inválidas silenciosamente
- **AND** SHALL informar que a completude contra o original depende de conferência humana, não de leitura automática do original

#### Scenario: Validar origem canônica e referências relacionadas
- **WHEN** uma linha física de `Origens` tiver `tipoRegistro` e IDs relacionados de venda, parcela e recebimento
- **THEN** SHALL considerar canônico somente o registro principal determinado por `tipoRegistro`, validar os demais como referências da mesma venda e exigir uma inclusão canônica para cada entidade
- **AND** totais por aba SHALL agrupar o contrato pela `origemAdministrativa` da venda, cuja inclusão canônica deve estar na mesma aba; origens físicas de parcelas/recebimentos podem estar em outra aba

### Requirement: Classificação das quatro abas

A importação SHALL mapear CONTROLE POR FORA para Ativo, as duas abas de prejuízos
para Prejuízo e JÁ ENCERRADOS para Ativo quitado. SHALL exigir consistência entre
classificação, parcelas e recebimentos comprovados. SHALL não criar Inativas nem
reconstruir registros deletados da fonte.

#### Scenario: Encerrado com saldo comprovadamente zero
- **WHEN** uma venda de Encerrados tiver todas as parcelas integralmente liquidadas
- **THEN** SHALL importá-la como Ativa quitada, disponível em Quitadas e não em Inativas

#### Scenario: Aba contradiz os valores
- **WHEN** Encerrados tiver pendência ou uma venda de Prejuízo tiver saldo zero
- **THEN** SHALL bloquear o contrato e o lote para conferência, sem inventar pagamento ou mudar o status por conveniência

### Requirement: Evidência visual sem inferência de pagamentos

A preparação SHALL representar por texto conferido verde como pago, vermelho como
atraso e branco/sem cor como pendente. A importação SHALL exigir valor recebido e
vínculos comprovados para parcelas pagas. Cor SHALL não fornecer valor, data ou forma
de pagamento nem substituir vencimento/referência na classificação após a carga.

#### Scenario: Verde sem valor recebido
- **WHEN** a preparação indicar parcela paga mas não houver valor recebido comprovado
- **THEN** SHALL bloquear o lote, sem assumir recebimento igual à base

#### Scenario: Pendente muda de situação com a referência
- **WHEN** uma parcela branca na origem estiver vencida na referência da consulta
- **THEN** SHALL aparecer atrasada pelas regras atuais, sem conservar a cor como situação financeira definitiva

#### Scenario: Reconciliar evidência textual e valores
- **WHEN** validar situação textual de parcela contra recebimentos/alocações e `dataReferencia`
- **THEN** `Paga` SHALL exigir liquidação integral comprovada; sem alocação, vencimento anterior SHALL exigir `Atrasada` e vencimento na referência ou posterior SHALL exigir `Pendente`
- **AND** divergência SHALL bloquear o lote sem inferir pagamento a partir da situação textual

#### Scenario: Conferir entrada histórica
- **WHEN** `temEntrada` for verdadeiro no contrato preparado
- **THEN** SHALL existir exatamente um recebimento do tipo `Entrada`, alocado somente à parcela 1 pelo valor-base exato, sem acréscimo
- **AND** data conhecida do recebimento SHALL coincidir com `dataVenda`; data desconhecida SHALL permanecer ausente

#### Scenario: Validar data de recebimento conhecida
- **WHEN** um recebimento histórico tiver data preenchida
- **THEN** a data SHALL estar entre `dataVenda` e `dataReferencia`, inclusive
- **AND** data anterior à venda ou posterior à referência SHALL bloquear o lote sem alterar datas

### Requirement: Validação e prévia sem mutação

Validar e apresentar prévia SHALL conferir estrutura, dados, relações, totais por
origem/estado e global, sem criar/migrar/alterar banco. SHALL separar erros e avisos
e emitir identidade do lote e conteúdo para conferência; qualquer erro SHALL impedir
carga integral. Valores desconhecidos não autorizados SHALL não virar defaults.

#### Scenario: Alterar o arquivo após a prévia
- **WHEN** o conteúdo fornecido à aplicação divergir do conteúdo confirmado na prévia
- **THEN** SHALL recusar a carga e exigir nova conferência, sem aplicar apenas o subconjunto ainda válido

#### Scenario: Identidade semântica independe do pacote XLSX
- **WHEN** reempacotar o mesmo conteúdo ou reordenar linhas sem alterar valores/ordens contratuais
- **THEN** o digest SHA-256 SHALL permanecer igual
- **AND** alterar qualquer campo semântico SHALL produzir digest diferente

#### Scenario: Prévia imutável sem acesso ao banco
- **WHEN** criar a prévia a partir da planilha lida
- **THEN** SHALL apresentar lote/referência, contagens/totais calculados, erros e avisos em coleções imutáveis
- **AND** SHALL não criar, migrar ou alterar banco; aviso de completude manual SHALL não substituir erros nem alegar validação da planilha original

#### Scenario: Arquivo inseguro ou malformado
- **WHEN** houver fórmula, macro, relacionamento externo, pacote criptografado, mesclagem em dados, estrutura inválida ou limite de leitura excedido
- **THEN** SHALL recusar explicitamente, sem executar conteúdo, truncar dados ou publicar informações pessoais no diagnóstico padrão

### Requirement: Carga inicial integral e confirmada

A aplicação do lote SHALL exigir destino explícito vazio preparado, revisão esperada,
conferência de conteúdo e execução offline sem a API ativa. Dados, proveniência e
registro do lote SHALL ser confirmados atomicamente. SHALL não mesclar banco populado,
aplicar carga parcial ou anunciar sucesso antes de confirmação.

#### Scenario: Confirmar todas as entidades
- **WHEN** aplicar lote válido com backup verificado em banco vazio e revisão conferida
- **THEN** SHALL gravar todas as entidades e o lote uma vez e permitir reabertura com mesmos IDs, vínculos, totais e revisão confirmada

#### Scenario: Concorrência ou erro durante a gravação
- **WHEN** outra escrita mudar a revisão ou ocorrer falha/cancelamento antes do commit
- **THEN** SHALL não publicar carga parcial nem registro de lote confirmado e SHALL preservar o estado anterior
- **AND** SHALL não tentar outra vez automaticamente

### Requirement: Reconhecimento durável do lote

O sistema SHALL reconhecer loteId e identidade semântica já confirmados, sem gravar
novamente ou avançar revisão. Mesmo ID com conteúdo diferente ou outro lote em base
populada SHALL produzir conflito. Reconhecimento SHALL continuar válido após comandos
posteriores, sem restaurar o snapshot original.

#### Scenario: Reempacotar e reexecutar o mesmo lote
- **WHEN** o XLSX mudar apenas metadados/empacotamento e conservar conteúdo normalizado do lote confirmado
- **THEN** SHALL informar já importado sem duplicar entidades ou reverter pagamentos novos

#### Scenario: Reutilizar ID com conteúdo alterado
- **WHEN** fornecer mesmo loteId com valores, vínculos ou identificação diferentes
- **THEN** SHALL recusar como conflito, sem atualizar registros existentes

### Requirement: Confirmação incerta exige consulta

Falha ao determinar o resultado do commit SHALL ser distinta de sucesso e rollback
comprovados. A ferramenta SHALL permitir consultar o registro do lote por identidade
sem repetir importação, restaurar backup ou deduzir sucesso pela semelhança de nomes.

#### Scenario: Perder resposta após confirmação
- **WHEN** a resposta da carga se perder e o registro do lote estiver confirmado
- **THEN** a consulta SHALL revelar o lote confirmado e seus totais/identidade sem nova gravação

#### Scenario: Consulta indisponível após resultado incerto
- **WHEN** a carga ficar indeterminada e a consulta do lote falhar
- **THEN** SHALL manter a incerteza e orientar conferência, sem sugerir repetição cega

### Requirement: Privacidade e separação da carga real

Original, cópia preenchida, backups e relatórios pessoais SHALL permanecer fora do
versionamento e de evidências públicas. Desenvolvimento/testes SHALL usar fixtures
sintéticas. Planejamento/apply de desenvolvimento SHALL não executar carga real;
essa execução e aceite operacional exigem autorização própria posterior.

#### Scenario: Executar testes e revisar o diff
- **WHEN** executar verificações do importador e revisar os arquivos da Change
- **THEN** SHALL usar somente dados fictícios e não incluir XLSX real, nomes, contatos, banco, backup ou logs pessoais no Git
