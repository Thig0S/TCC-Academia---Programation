# Spec Delta

## MODIFIED Requirements

### Requirement: Períodos e relatório mensal reconciliáveis

Consultas de período e mês SHALL usar as projeções vigentes, com vendas apenas Ativas
e recebimentos datados de todos os status pela data efetiva. Mês selecionado SHALL
não alterar a referência da posição atual. Resultados SHALL preservar detalhamento,
ordenações, totais separados e série diária completa, sem reconstruir dívida histórica.
Relatório mensal SHALL transportar também coleção e total de recebimentos sem data
de todo o histórico, explicitamente separados da movimentação mensal.

#### Scenario: Conferir bordas e soma diária
- **WHEN** consultar período inclusivo e mês com entrada, lote sintético, Individual e status mistos
- **THEN** SHALL incluir movimentos nas duas bordas uma vez, excluir externos e manter recebimentos de vendas fora do período
- **AND** somente vendas Ativas vendidas no intervalo SHALL integrar vendas; soma diária SHALL igualar recebido mensal

#### Scenario: Preservar posição e prejuízo separado
- **WHEN** selecionar outro mês com a mesma referência civil
- **THEN** SHALL alterar apenas a movimentação mensal, mantendo saldos e atrasos na referência
- **AND** pendências Prejuízo SHALL ficar separadas, identificando linhas não somadas por já haver recebimentos no contrato, inclusive sem data

#### Scenario: Mês vazio, extremos e parâmetros inválidos
- **WHEN** consultar mês vazio ou datas civis extremas válidas, intervalo invertido, ano fora de 1–9999 ou mês fora de 1–12
- **THEN** mês vazio SHALL retornar totais mensais zero e todos seus dias com zero, preservando a posição na referência
- **AND** extremos válidos SHALL não transbordar; parâmetros inválidos SHALL falhar como validação, sem escrita

#### Scenario: Conferir recebimentos sem data sem classificá-los por mês
- **WHEN** consultar dois meses distintos de uma base com recebimentos importados sem data em vários status
- **THEN** SHALL manter a mesma coleção/total não mensal de sem data, sem incluí-los em intervalo, indicador mensal ou série diária
- **AND** SHALL projetar a partir do mesmo snapshot/revisão, sem gravação ou cálculo duplicado no mapper

### Requirement: Respostas próprias e protegidas

Respostas SHALL conter dados próprios da aplicação, centavos inteiros exatos, datas
civis, nulabilidade legada e proveniência explícitas, com coleções protegidas contra
mutação. SHALL não expor entidades persistentes, raízes de domínio ou detalhes internos
de resultado. Detalhe SHALL preservar cliente, contrato, parcelas, recebimentos e
alocações com suas identidades e ordens, sem preencher desconhecidos por dedução.

#### Scenario: Conferir detalhe após reabertura
- **WHEN** consultar venda reaberta com descrição ausente, nota Unicode, entrada, lote sintético e Individual corrigido
- **THEN** SHALL preservar nulabilidade, campos, valores, origens, vínculos e ordem de histórico, sem ordenar recebimentos pela data
- **AND** montantes SHALL ser centavos inteiros, sem conversão por ponto flutuante ou formatação monetária no contrato interno

#### Scenario: Impedir alteração através da resposta
- **WHEN** um consumidor tentar modificar coleções de uma resposta ou conservar uma resposta antes de outra operação
- **THEN** SHALL não conseguir mutar o snapshot, outras respostas ou estado persistido através dessas coleções

#### Scenario: Preservar desconhecidos após novo pagamento
- **WHEN** registrar novo pagamento completo em venda importada com CPF desconhecido e histórico sem data
- **THEN** SHALL manter os desconhecidos e proveniência anteriores e devolver novo pagamento completo confirmado, sem converter histórico em Individual
