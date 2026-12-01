# preparacao-validacao-planilha Specification

## Purpose

Preparar uma seleção rastreável da carteira histórica para avaliação privada com a
equipe, sem inferir fatos financeiros ou confundir simulações com operação real.

## Requirements

### Requirement: Conversão assistida preserva a fonte

A ferramenta SHALL ler uma cópia explícita das quatro abas em modo somente leitura,
produzir candidatos e pendências em arquivos privados novos e identificar a versão
da fonte. Conversão SHALL não abrir banco, modificar a fonte nem confirmar contratos
automaticamente.

#### Scenario: Preparar candidatos das quatro abas
- **WHEN** fornecer fonte compatível e destino novo para preparação
- **THEN** SHALL inventariar linhas não vazias das quatro abas, inclusive auxiliares e mesclagens, preservando coordenadas e bytes-fonte
- **AND** SHALL produzir candidatos revisáveis e pendências, sem SQLite ou exposição de células no terminal

#### Scenario: Rejeitar fonte insegura
- **WHEN** houver fórmula, macro, link externo, criptografia, XML inseguro, pacote inválido ou limites excedidos
- **THEN** SHALL recusar sem executar conteúdo ou publicar valores pessoais e sem deixar saída parcial anunciada como válida

### Requirement: Propostas não substituem fatos conferidos

A preparação SHALL distinguir informação lida, proposta e decisão humana. Bloco/PC
SHALL apenas sugerir fronteira contratual; nome/CPF/data SHALL não autorizar fusão.
Cor SHALL não provar montante recebido. Ausências indispensáveis ou interpretação
ambígua SHALL gerar pendência, nunca dados financeiros presumidos.

#### Scenario: Resolver contrato e pagamento ambíguos
- **WHEN** houver nome repetido, reinício de PC, texto misto em valor/status ou parcela verde sem montante comprovado
- **THEN** SHALL exigir revisão do candidato e comprovação dos campos necessários ou exclusão do contrato inteiro
- **AND** SHALL não assumir que parcela paga recebeu o valor-base nem inventar data/forma ou contato

#### Scenario: Preservar tipos exatos
- **WHEN** a fonte contiver datas Excel, datas textuais, centavos ou identificação com zeros iniciais
- **THEN** SHALL converter somente tipos inequívocos, sem fuso, arredondamento ou perda de identificação
- **AND** ambiguidades e datas impossíveis SHALL ser apresentadas como pendências

#### Scenario: Sugerir contato somente com rótulo explícito
- **WHEN** o texto de `CLIENTE` contiver CPF ou telefone identificado por `CPF:` ou `TEL:`
- **THEN** SHALL sugerir o campo separado somente se o identificador completo passar sua validação
- **AND** texto sem rótulo, inválido, conflitante ou com sobra ambígua SHALL permanecer integral como pendência, sem atribuição automática

### Requirement: Seleção parcial explícita com cobertura integral

A revisão SHALL selecionar somente contratos completos e aprovados. Manifesto
privado SHALL cobrir todas as linhas não vazias das quatro abas e distinguir
inclusão, duplicata conferida, não financeira e exclusão/pendência, com motivo.
Cobertura da fonte SHALL não significar carteira integralmente importada.

#### Scenario: Excluir contrato incompleto
- **WHEN** candidato tiver parcela ou recebimento sem dados indispensáveis ou vínculos não resolvidos
- **THEN** SHALL excluir o contrato com todas as dependências do lote selecionado e registrar o motivo no manifesto
- **AND** SHALL não omitir silenciosamente suas linhas nem classificá-las como não financeiras

#### Scenario: Conferir totais do subconjunto
- **WHEN** exportar seleção com exclusões aprovadas
- **THEN** SHALL reconciliar contagens, base, recebidos datados/sem data, acréscimos e saldo dos contratos incluídos por origem/status e global
- **AND** SHALL apresentar cobertura/exclusões separadas, sem tratar valores desconhecidos dos excluídos como zero ou alegar total da carteira completa

#### Scenario: Dependência cruza contrato excluído
- **WHEN** parcela, recebimento, alocação ou vínculo aprovado depender de entidade excluída
- **THEN** SHALL impedir exportação válida até resolver a seleção, sem gerar lote financeiro inconsistente

### Requirement: Aprovação vinculada à versão revisada

Solicitante SHALL preparar/revisar candidatos; equipe SHALL aprovar seleção,
exclusões e totais antes da carga privada. A versão da fonte e a identidade do
manifesto/seleção SHALL acompanhar o lote. Aprovação SHALL não ser presumida por
sucesso do parser, geração do pacote ou conclusão de testes.

#### Scenario: Alterar dados depois da revisão
- **WHEN** fonte, decisões, seleção ou dados financeiros mudarem após conferência
- **THEN** SHALL invalidar a identidade anterior e exigir nova exportação, prévia e aprovação da equipe
- **AND** SHALL impedir aplicação com digest/seleção antigos

#### Scenario: Exportar sem aprovação presumida
- **WHEN** criar arquivo padronizado válido a partir de revisão completa
- **THEN** SHALL identificar que ele ainda depende da aprovação humana e da autorização de carga
- **AND** SHALL não iniciar API, aplicar o lote nem registrar aceite humano automaticamente

### Requirement: Privacidade e execução separada

A ferramenta SHALL manter arquivos preenchidos, manifestos e registros de aceite
fora do repositório e de evidências públicas. Desenvolvimento SHALL usar somente
fixtures sintéticas. Preparação/carga privadas e avaliação com identificação real
SHALL depender de autorização posterior e acesso restrito à equipe.

#### Scenario: Encerrar desenvolvimento técnico
- **WHEN** concluir código e verificações da Change
- **THEN** SHALL entregar runbook e evidências sintéticas sem executar conversão/carga real ou declarar aceite da carteira

#### Scenario: Autorizar sessão privada posteriormente
- **WHEN** houver solicitação posterior com destino explícito e aprovação da equipe vinculada à seleção
- **THEN** SHALL permitir execução privada conforme runbook sem publicar dados, traces ou capturas reais
- **AND** resultado técnico, conferência dos dados e avaliação humana SHALL ser registrados como estados distintos
