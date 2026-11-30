# Spec Delta

## ADDED Requirements

### Requirement: Representação explícita de legado no contrato local

Respostas `/api/v1` SHALL representar proveniência de venda/recebimento, CPF/telefone
desconhecidos e data/forma desconhecidas do histórico importado como null, sem
sentinelas. SHALL distinguir HistoricoImportado de Individual e entrada importada
de nativa. API e cliente SHALL evoluir coordenadamente, preservando tipos exatos,
IDs opacos, revisão textual e no-store, sem prometer compatibilidade com cliente antigo.

#### Scenario: Consultar legado e preservar tipos
- **WHEN** consultar detalhe importado com CPF/telefone ausentes e recebimento de 11.000 sem data/forma
- **THEN** SHALL devolver null nos campos desconhecidos, centavos numéricos exatos e proveniência textual explícita
- **AND** revisão SHALL continuar textual inclusive além da precisão JavaScript, sem expor caminho de planilha ou dados internos do lote

#### Scenario: Cliente incompatível rejeita em vez de inventar
- **WHEN** cliente antigo não reconhecer proveniência, origem ou nulabilidade novas
- **THEN** SHALL ser documentada a necessidade de atualização coordenada, sem mascarar nulls com valores fictícios

### Requirement: Relatório transporta histórico sem data separado

Relatório mensal SHALL transportar `recebimentosSemData` e
`totalRecebidoSemDataCentavos`, de todo o histórico e todos os status, com links por
identidade da venda. Esses valores SHALL não integrar total mensal, série diária ou
consultas de intervalo. Forma desconhecida em recebimento datado SHALL ser null sem
retirar seu valor do período correto.

#### Scenario: Mesmo histórico em dois meses
- **WHEN** consultar relatório de dois meses com a mesma referência e snapshot
- **THEN** SHALL conservar coleção/total sem data e variar apenas movimentos datados pertinentes
- **AND** totais monetários SHALL continuar números inteiros seguros

### Requirement: Exceções legadas não são selecionáveis pelo cadastro

Cadastro e baixa/correção comuns SHALL continuar exigindo dados completos. Edição
de cliente SHALL permitir manter null autorizado apenas após conferir proveniência
persistida e valor anterior. SHALL não criar endpoint de importação ou aceitar flags
para transformar cadastro comum em legado. Histórico importado SHALL ser imutável
pelas rotas de correção existentes.

#### Scenario: Tentar usar proveniência para contornar validação
- **WHEN** enviar cadastro incompleto acompanhado de campo extra legado/importado
- **THEN** SHALL continuar rejeitando os obrigatórios ausentes, sem persistir proveniência importada
- **AND** SHALL não haver endpoint HTTP que aceite arquivo ou comando de carga de lote

#### Scenario: Editar legado e recusar remoção indevida
- **WHEN** editar cliente importado mantendo CPF null já desconhecido ou tentar apagar CPF conhecido
- **THEN** SHALL respectivamente permitir a manutenção válida ou recusar a remoção, com revisão/conflito e erros privados preservados

#### Scenario: Proteções locais permanecem
- **WHEN** acessar novas representações sem credencial válida ou de origem não admitida pelo proxy
- **THEN** SHALL continuar recusando antes do negócio, sem login humano, CORS permissivo, vazamento de segredo ou listener externo
