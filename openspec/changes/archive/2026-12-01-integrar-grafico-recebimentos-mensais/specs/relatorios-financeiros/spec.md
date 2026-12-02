# Spec Delta

## MODIFIED Requirements

### Requirement: Análises mensais identificadas

Relatórios SHALL apresentar Recebimentos no mês de todos os status por data efetiva e Vendas no mês apenas de Ativas, pelo mês civil da referência com início/fim inclusivos. O total de vendas SHALL usar o total efetivo com acréscimos aceitos; a entrada SHALL contar como recebimento da parcela 1 uma vez. A seção expansível de Recebimentos SHALL apresentar o total e a tabela integral; quando aberta, SHALL incluir o gráfico único de barras diárias baseado nos valores efetivos do mês e a tabela diária equivalente. Não SHALL duplicar essa visualização nem apresentar gráficos de tendências ou por categoria.

#### Scenario: Conferir recebimentos sem dupla contagem
- **WHEN** o mês contiver entrada e lote de várias parcelas, inclusive de venda de outro mês
- **THEN** SHALL listar entrada e lote uma vez cada, com origem, venda, data, forma, valor e soma exata em BRL
- **AND** SHALL incluir primeiro e último dia do mês e excluir recebimentos externos
- **AND** SHALL não somar alocações ou valor separado da entrada novamente nem confundir vencimento e data efetiva
- **AND** a linha de origem Entrada SHALL corresponder à parcela 1 Paga no detalhe

#### Scenario: Conferir vendas do mês
- **WHEN** houver vendas Ativas, Inativas e Prejuízo dentro e fora do mês da referência
- **THEN** SHALL listar apenas Ativas do período, abertas ou quitadas, com cliente, data e total efetivo
- **AND** SHALL informar quantidade e total vendido sem filtrar pela data de pagamentos ou situação financeira atual

#### Scenario: Reconciliar entrada e lote na mesma venda
- **WHEN** cadastrar R$ 2.000,00 em 10x com entrada de R$ 200,00 e pagar parcelas 2 e 3 por R$ 400,00 no mesmo mês
- **THEN** recebimentos SHALL totalizar R$ 600,00, em uma entrada e um lote
- **AND** detalhe SHALL mostrar 3/10 pagas e saldo R$ 1.400,00; indicadores e consulta por período SHALL reconciliar sem duplicação

#### Scenario: Preservar dinheiro recebido de venda inativada
- **WHEN** uma venda com recebimento no mês for inativada ou marcada Prejuízo
- **THEN** SHALL manter esse recebimento na seção mensal, mas retirar a venda do total operacional de Vendas no mês

#### Scenario: Incluir venda reativada nas posições operacionais
- **WHEN** uma venda Inativa for reativada como Ativa
- **THEN** SHALL voltar uma única vez às seções operacionais aplicáveis conforme período e saldo atual
- **AND** seus recebimentos históricos SHALL permanecer no mês da data efetiva, sem duplicação

#### Scenario: Abrir a seção de recebimentos com gráfico e tabela
- **WHEN** a pessoa expandir “Recebimentos no mês” para um mês consultado
- **THEN** SHALL encontrar na mesma seção o total, o gráfico diário único e a tabela dos movimentos
- **AND** o gráfico SHALL usar os totais agregados por data efetiva para todos os status, exibir todos os dias do mês (inclusive dias com zero) em BRL e permanecer associado ao mês selecionado
- **AND** SHALL haver uma tabela diária equivalente acessível, com os mesmos valores exatos das barras; a soma diária SHALL reconciliar com o total mensal em centavos
- **AND** recolher a seção SHALL manter visíveis seu título e total; SHALL não haver cópia do gráfico fora dessa seção
- **AND** em mês sem recebimentos SHALL mostrar zero para todos os dias e mensagem de vazio, sem erro de escala ou divisão por zero
