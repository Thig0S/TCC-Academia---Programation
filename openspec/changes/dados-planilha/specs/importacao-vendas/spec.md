# Spec Delta

## MODIFIED Requirements

### Requirement: Modelo padronizado separado do original

A ferramenta SHALL gerar modelo XLSX vazio versionado e instruções de preparação
das quatro abas originais. A preparação SHALL poder ser manual ou assistida com
revisão explícita. A importação SHALL ler somente formato padronizado suportado,
sem modificar a fonte ou aceitar diretamente o original como lote confirmado.

#### Scenario: Gerar e conferir o modelo
- **WHEN** solicitar o modelo num destino novo
- **THEN** SHALL produzir estrutura vazia utilizável, com versão e tipos documentados, sem registros reais
- **AND** SHALL não sobrescrever arquivo existente ou abrir/modificar a planilha original

#### Scenario: Receber formato original em vez do modelo
- **WHEN** fornecer o XLSX heterogêneo original ou versão/cabeçalhos incompatíveis ao comando de importação
- **THEN** SHALL recusar a importação com diagnóstico de formato, sem adaptar silenciosamente a fonte

#### Scenario: Converter original em etapa separada
- **WHEN** solicitar explicitamente preparação assistida
- **THEN** SHALL produzir candidatos e pendências privados, sujeitos a revisão e exportação padronizada posteriores
- **AND** SHALL não interpretar automaticamente texto/cores como fatos financeiros confirmados ou iniciar carga

### Requirement: Identidade e proveniência conferidas

Cada venda, parcela e recebimento SHALL ter chave de origem explícita e vínculos
verificáveis. Preparação SHALL usar bloco e reinício de PC como orientação e resolver
reaparições entre blocos/abas antes da carga. Nomes, CPF e datas SHALL não funcionar
como chaves únicas ou autorizar união automática de contratos.

#### Scenario: Separar contratos de cliente repetido
- **WHEN** duas vendas conferidas tiverem mesmo nome/data e reinício de PC
- **THEN** SHALL aceitar identidades distintas e preservar suas parcelas sem fusão

#### Scenario: Duplicidade ainda não resolvida
- **WHEN** houver chave repetida, origem duplicada ou possível repetição entre abas sem decisão explícita dentro do lote exportado
- **THEN** SHALL bloquear todo o lote e identificar as coordenadas/códigos de pendência sem gravar

#### Scenario: Conferir cobertura declarada
- **WHEN** o lote declarar inclusão, duplicata conferida ou linha não financeira nas quatro abas
- **THEN** SHALL conferir referências e contagens declaradas sem omitir linhas inválidas silenciosamente
- **AND** SHALL informar que a completude contra o original depende de conferência humana, não de leitura automática do original pelo importador

#### Scenario: Validar origem canônica e referências relacionadas
- **WHEN** uma linha física de `Origens` v1 tiver `tipoRegistro` e IDs relacionados de venda, parcela e recebimento
- **THEN** SHALL considerar canônico somente o registro principal determinado por `tipoRegistro`, validar os demais como referências da mesma venda e exigir uma inclusão canônica para cada entidade
- **AND** totais por aba SHALL agrupar o contrato pela `origemAdministrativa` da venda, cuja inclusão canônica deve estar na mesma aba; origens físicas de parcelas/recebimentos podem estar em outra aba

#### Scenario: Vincular várias entidades à mesma linha no v2
- **WHEN** uma linha física real comprovar venda, parcela e recebimento no formato v2
- **THEN** SHALL preservar uma origem física e vínculos canônicos tipados para cada entidade sem criar coordenadas fictícias ou duplicar valores
- **AND** duplicatas SHALL referenciar o vínculo canônico correto, e contagens de linhas SHALL contar coordenadas físicas distintas

## ADDED Requirements

### Requirement: Compatibilidade versionada da importação

A ferramenta SHALL aceitar v1 e v2 explicitamente, preservar digest e reconhecimento
de lotes v1 e transportar origens/metadados v2 sem perda. Versão desconhecida ou
mistura de contratos SHALL ser recusada. Schema novo SHALL usar migração verificável
sem reescrever a origem ou identidade semântica dos lotes antigos.

#### Scenario: Reabrir e reconhecer lote v1 após atualização
- **WHEN** atualizar banco conhecido e consultar ou reapresentar lote v1 já confirmado
- **THEN** SHALL preservar IDs, digest, revisão original, origem e comportamento de replay sem nova escrita financeira

#### Scenario: Reabrir e recuperar lote v2
- **WHEN** aplicar lote v2 e executar backup, restauração e reabertura
- **THEN** SHALL conservar entidades, vínculos múltiplos, origem física, escopo de avaliação, identidade da seleção e revisão
- **AND** cada nova carga SHALL manter lease, backup verificado e transação integral

### Requirement: Lote selecionado não implica mesclagem

Uma seleção parcial aprovada SHALL formar um lote completo, com exclusões
identificadas em manifesto privado vinculado por identidade. Aplicação SHALL
confirmar integralmente esse lote em banco vazio, nunca omitir erros durante a
transação, mesclar complementos ou restaurar simulações automaticamente.

#### Scenario: Aplicar seleção válida com contratos excluídos fora do lote
- **WHEN** todos os contratos selecionados estiverem completos e prévia/seleção estiverem aprovadas
- **THEN** SHALL aplicar todas as entidades selecionadas uma vez e registrar o escopo parcial
- **AND** contratos excluídos SHALL não aparecer como dados financeiros fictícios nem erro silenciosamente ignorado

#### Scenario: Complementar a carteira de avaliação
- **WHEN** resolver pendências e aprovar uma seleção nova
- **THEN** SHALL exigir outro banco vazio e nova identidade de lote
- **AND** SHALL preservar banco anterior e suas simulações, sem mesclar ou alegar continuidade operacional
