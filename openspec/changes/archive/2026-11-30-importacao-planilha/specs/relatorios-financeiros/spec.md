# Spec Delta

## ADDED Requirements

### Requirement: Recebimentos históricos sem data não são movimentação mensal

Relatórios SHALL apresentar seção e total de recebimentos importados sem data,
explicitamente de todo o histórico e todos os status, sem atribuição ao mês exibido.
SHALL listar valor conhecido, origem, forma conhecida ou desconhecida e vínculo à
venda, sem truncamento silencioso. Esses recebimentos SHALL ficar fora do mensal,
intervalos datados e série diária, mas continuar no pago e saldo do contrato.

#### Scenario: Separar mensal e histórico sem data
- **WHEN** houver 11.000 sem data e 7.000 recebidos no mês com forma desconhecida
- **THEN** seção mensal e série diária SHALL totalizar 7.000 e seção sem data SHALL totalizar 11.000 uma vez
- **AND** SHALL mostrar a forma desconhecida em texto, sem excluir o recebimento datado do mês

#### Scenario: Mudar mês e conservar a origem histórica
- **WHEN** consultar outro mês da mesma base/referência
- **THEN** SHALL manter coleção/total sem data independentes do mês e atualizar somente movimentos datados pertinentes
- **AND** título e explicação SHALL impedir interpretação desse total como recebido no mês ou saldo pendente

#### Scenario: Inativar ou marcar Prejuízo
- **WHEN** uma venda com recebimento sem data for inativada ou marcada Prejuízo pelas transições permitidas
- **THEN** SHALL manter o recebimento na seção sem data, sem estorno ou mês fictício
- **AND** Prejuízo com qualquer recebimento SHALL continuar fora do total elegível de contratos sem recebimentos

#### Scenario: Conferir vazio e acessar o detalhe
- **WHEN** não houver recebimentos sem data ou acionar o link de um item pelo teclado
- **THEN** SHALL respectivamente mostrar zero/ausência próprios ou abrir a venda correta pelo ID opaco com foco lógico
- **AND** a seção SHALL ser legível e operável nos dois temas e viewports existentes

### Requirement: Contatos legados desconhecidos nas posições de cobrança

Saldos e parcelas vencidas SHALL preservar os campos de contato conhecidos e indicar
os ausentes como “Não informado no legado”. SHALL não fabricar CPF/telefone ou
retirar venda das posições financeiras apenas por ausência de contato.

#### Scenario: Saldo legado sem contatos
- **WHEN** venda Ativa com saldo e atraso não tiver CPF/telefone comprovados
- **THEN** SHALL permanecer nas posições elegíveis com seus valores/vencimentos corretos e desconhecidos textuais
- **AND** SHALL preservar ordenação, identidade e navegação para detalhes
