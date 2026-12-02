# relatorios-financeiros Specification

## Purpose

Permitir conferir os recebimentos e vendas do mês da sessão e distinguir essa
análise da posição atual de saldos e atrasos, sem prometer exportação real.

## Requirements

### Requirement: Análises mensais identificadas

Relatórios SHALL apresentar Recebimentos no mês de todos os status por data efetiva e Vendas no mês apenas de Ativas, pelo mês civil selecionado, inicialmente o da referência, com início/fim inclusivos. O total de vendas SHALL usar o total efetivo com acréscimos aceitos; a entrada SHALL contar como recebimento da parcela 1 uma vez. SHALL oferecer seleção mensal, indicadores contextuais e gráficos, sem duplicar a faixa global da Visão Geral. A seção expansível de Recebimentos SHALL apresentar o total e a tabela integral; quando aberta, SHALL incluir o único gráfico de barras diárias baseado nos valores efetivos do mês e a tabela diária equivalente acessível. Não SHALL duplicar essa visualização nem apresentar gráficos de tendências ou por categoria.

#### Scenario: Conferir recebimentos sem dupla contagem
- **WHEN** o mês contiver entrada e lote de várias parcelas, inclusive de venda de outro mês
- **THEN** SHALL listar entrada e lote uma vez cada, com origem, venda, data, forma, valor e soma exata em BRL
- **AND** SHALL incluir primeiro e último dia do mês e excluir recebimentos externos
- **AND** SHALL não somar alocações ou valor separado da entrada novamente nem confundir vencimento e data efetiva
- **AND** a linha de origem Entrada SHALL corresponder à parcela 1 Paga no detalhe

#### Scenario: Conferir vendas do mês
- **WHEN** houver vendas Ativas, Inativas e Prejuízo dentro e fora do mês selecionado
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

### Requirement: Posição de saldos e parcelas vencidas

Relatórios SHALL apresentar Parcelas em aberto como posição de saldos positivos por venda Ativa e Parcelas vencidas como pendências atrasadas somente de Ativas, na referência da sessão. SHALL exibir CPF e telefone em ambas, primeiro vencimento pendente na posição em aberto e ordenar essa posição e as vencidas pelas datas respectivas crescentes. SHALL manter totais próprios separados das análises mensais.

#### Scenario: Distinguir posição atual de movimentação mensal
- **WHEN** uma venda Ativa de mês anterior ainda tiver saldo e parcela atrasada na referência
- **THEN** SHALL aparecer na posição em aberto e sua parcela na seção de vencidas, mesmo ausente das vendas do mês
- **AND** posição em aberto SHALL identificar cliente, CPF, telefone, data da venda, primeiro vencimento pendente e saldo; vencidas SHALL identificar venda, CPF, telefone, número, vencimento e valor da parcela
- **AND** após receber a parcela SHALL atualizar ambas as posições coerentemente com os detalhes, sem alterar a referência

#### Scenario: Ordenar vencimentos sem perder origem
- **WHEN** houver datas diferentes, empates e múltiplas parcelas vencidas
- **THEN** Parcelas em aberto SHALL ordenar pelo primeiro vencimento pendente e vencidas SHALL ordenar por vencimento crescente, mantendo empates estáveis
- **AND** o link existente no nome do cliente SHALL abrir o detalhe identificado pelo mesmo ID

### Requirement: Grid separado de contratos em Prejuízo

Relatórios SHALL exibir pendências das vendas Prejuízo em grid próprio, sem incluí-las no total operacional em aberto. SHALL mostrar contratos com ou sem pagamentos, mas somar no total de prejuízo somente parcelas pendentes de contratos sem nenhum pagamento, distinguindo visualmente linhas não somadas.

#### Scenario: Mostrar contrato com recebimento anterior sem somar
- **WHEN** uma venda Prejuízo tiver entrada ou outra parcela paga e ainda tiver parcelas pendentes
- **THEN** SHALL mostrar suas pendências no grid, sem contribuir para o total de prejuízo
- **AND** o pagamento anterior SHALL continuar visível no relatório mensal da data efetiva

#### Scenario: Somar somente contratos sem pagamento
- **WHEN** uma venda Prejuízo não tiver recebimentos e tiver duas parcelas pendentes
- **THEN** SHALL somar ambas pelo valor-base uma vez no total separado de prejuízo, sem modificar saldo ou registrar recebimento

### Requirement: Consulta completa e estados vazios

Relatórios SHALL exibir os registros elegíveis sem truncamento silencioso, com moeda e datas em pt-BR e mensagens de vazio por seção. SHALL permitir conferir a venda de origem pelos detalhes, sem modificar registros ao consultar ou navegar.

#### Scenario: Consultar sem resultados ou com muitos registros
- **WHEN** uma seção não tiver registros ou tiver mais de cinco
- **THEN** SHALL respectivamente exibir zero e mensagem de ausência, ou permitir acessar todos os registros elegíveis sem aplicar o limite dos resumos da Visão Geral
- **AND** links de origem SHALL preservar IDs completos e orientar foco ao título de destino

### Requirement: Exportação explicitamente indisponível

Relatórios SHALL apresentar Exportar relatório como ação ilustrativa com indisponibilidade explícita. Seu acionamento SHALL informar que exportação não está disponível no protótipo, sem gerar arquivo, transmitir dados ou anunciar sucesso.

#### Scenario: Acionar exportação ilustrativa
- **WHEN** a pessoa encontrar e acionar Exportar relatório, inclusive por teclado
- **THEN** SHALL encontrar explicação permanente de indisponibilidade e mensagem anunciável após acionamento
- **AND** SHALL não iniciar download, requisição de dados ou alteração na sessão, nem apresentar exportação concluída

### Requirement: Recebimentos históricos sem data não são movimentação mensal

Relatórios SHALL omitir a seção e o total próprios de recebimentos históricos sem data da página. Esses recebimentos SHALL permanecer fora do mensal, intervalos datados e série diária, mas continuar no pago e saldo do contrato, disponíveis no detalhe da venda. A omissão visual SHALL não apagar dados, atribuir datas ou alterar elegibilidade de Prejuízo.

#### Scenario: Separar mensal e histórico sem data
- **WHEN** houver 11.000 centavos sem data e 7.000 recebidos no mês com forma desconhecida
- **THEN** seção mensal e série diária SHALL totalizar 7.000 e a página SHALL não apresentar seção nem total histórico sem data
- **AND** SHALL mostrar a forma desconhecida em texto, sem excluir o recebimento datado do mês
- **AND** os 11.000 centavos sem data SHALL permanecer no pago/saldo e no detalhe do contrato

#### Scenario: Mudar mês e conservar a origem histórica
- **WHEN** consultar outro mês da mesma base/referência
- **THEN** SHALL atualizar somente movimentos datados pertinentes sem atribuir mês ao histórico sem data
- **AND** SHALL não apresentar esse histórico como categoria de pizza, total mensal ou saldo adicional

#### Scenario: Inativar ou marcar Prejuízo
- **WHEN** uma venda com recebimento sem data for inativada ou marcada Prejuízo pelas transições permitidas
- **THEN** SHALL preservar o recebimento no contrato, sem estorno ou mês fictício, e omitir a seção histórica de Relatórios
- **AND** Prejuízo com qualquer recebimento SHALL continuar fora do total elegível de contratos sem recebimentos

#### Scenario: Conferir vazio e acessar o detalhe
- **WHEN** não houver recebimentos sem data ou acessar o detalhe de uma venda pelos vínculos restantes de Relatórios
- **THEN** SHALL não criar seção vazia de histórico sem data e os links SHALL abrir a venda correta pelo ID opaco com foco lógico
- **AND** os dados sem data existentes no contrato SHALL continuar consultáveis no detalhe

### Requirement: Contatos legados desconhecidos nas posições de cobrança

Saldos e parcelas vencidas SHALL preservar os campos de contato conhecidos e indicar
os ausentes como “Não informado no legado”. SHALL não fabricar CPF/telefone ou
retirar venda das posições financeiras apenas por ausência de contato.

#### Scenario: Saldo legado sem contatos
- **WHEN** venda Ativa com saldo e atraso não tiver CPF/telefone comprovados
- **THEN** SHALL permanecer nas posições elegíveis com seus valores/vencimentos corretos e desconhecidos textuais
- **AND** SHALL preservar ordenação, identidade e navegação para detalhes

### Requirement: Quatro pizzas monetárias por contrato

Relatórios SHALL apresentar quatro pizzas: Vendas do mês, Parcelas em aberto, Parcelas vencidas e Prejuízo. Cada fatia SHALL representar o valor de um contrato por ID; cada denominador SHALL ser o total monetário da própria seção. SHALL fornecer legenda com identificação do contrato, BRL e percentual, sem somar universos sobrepostos ou confundir valor com quantidade.

#### Scenario: Reconciliar vendas e posições
- **WHEN** houver vendas do mês e contratos Ativos com saldos e parcelas vencidas
- **THEN** pizza de vendas SHALL usar total efetivo de vendas Ativas do período; aberto SHALL usar saldo por venda Ativa; vencidas SHALL somar valores-base vencidos por venda Ativa
- **AND** cada soma de fatias em centavos SHALL igualar seu indicador/tabela, com percentuais relativos somente à própria seção
- **AND** vencidas SHALL continuar identificadas como parte do aberto, não valor adicional

#### Scenario: Aplicar elegibilidade de Prejuízo
- **WHEN** houver contratos Prejuízo com e sem recebimentos e múltiplas parcelas pendentes
- **THEN** a pizza SHALL agregar por contrato somente as pendências elegíveis para o total de Prejuízo
- **AND** contratos com recebimentos SHALL continuar na tabela detalhada identificados fora do total e da pizza

#### Scenario: Preservar identidade com nomes iguais e muitas fatias
- **WHEN** duas vendas tiverem o mesmo nome de cliente ou houver mais de cinco contratos
- **THEN** SHALL manter fatias distintas por ID e permitir consultar todas as identificações/valores na legenda sem agrupamento ou corte silencioso
- **AND** os links SHALL preservar o ID completo do contrato e nenhum total SHALL ser alterado por ordem visual

#### Scenario: Renderizar zero ou um contrato
- **WHEN** o total da seção for zero ou houver somente um contrato com valor positivo
- **THEN** SHALL respectivamente mostrar zero/ausência sem pizza fictícia ou um círculo completo correspondente a 100% do valor
- **AND** SHALL não mostrar geometria inválida ou percentuais indefinidos; arredondamento percentual SHALL não alterar os centavos

#### Scenario: Recusar apresentação gráfica inconsistente
- **WHEN** a soma dos valores disponíveis para as fatias divergir do total da seção
- **THEN** SHALL informar indisponibilidade do gráfico em vez de apresentar proporções falsamente conciliadas
- **AND** SHALL preservar os totais/detalhes recebidos sem reescrever valores ou ocultar a divergência

### Requirement: Gráfico diário compacto sem lista extensa

Relatórios SHALL manter um gráfico de barras diário em card com área gráfica de até 280 CSS px de altura a 100% de zoom, sem tabela/lista de todos os dias. SHALL permitir consultar data e valor exato de qualquer dia por controle compacto acessível sem hover. A série SHALL conter todos os dias civis e somar o recebido mensal em centavos.

#### Scenario: Consultar dia por teclado
- **WHEN** escolher um dia pelo controle de consulta, inclusive dia sem movimento
- **THEN** SHALL exibir e disponibilizar à tecnologia assistiva sua data e valor em BRL, inclusive zero
- **AND** SHALL não expandir a lista/tabela diária de 28–31 linhas na página

#### Scenario: Respeitar calendário e pagamentos únicos
- **WHEN** consultar fevereiro bissexto, virada dezembro/janeiro ou mês sem recebimentos
- **THEN** SHALL oferecer todos e somente os dias do mês civil e agregar entrada, lote e individual uma única vez por data efetiva, de todos os status
- **AND** mês vazio SHALL mostrar mensagem de ausência e valores zero sem barras fictícias

#### Scenario: Corrigir data e aplicar outro mês
- **WHEN** corrigir um pagamento para outro mês e aplicar a consulta correspondente
- **THEN** SHALL retirá-lo da série/total anterior e incluí-lo uma vez no novo dia/mês sem novo recebimento
- **AND** consulta diária SHALL iniciar no primeiro dia do novo mês sem roubar foco; troca de status SHALL não apagar dinheiro recebido

### Requirement: Seleção mensal e detalhes preservados no refinamento

Relatórios SHALL manter seleção mensal civil 0001–9999 e cinco detalhes expansíveis independentes inicialmente recolhidos: Recebimentos no mês, Vendas do mês, Parcelas em aberto, Parcelas vencidas e Prejuízo. SHALL conservar indicadores, tabelas completas, ordenação, contatos e vínculos por ID; alterar mês SHALL não alterar referência ou posições atuais nem recolher detalhes ou deslocar foco inesperadamente.

#### Scenario: Alterar mês com posições e expansões
- **WHEN** aplicar outro mês/ano válido com duas seções abertas
- **THEN** SHALL atualizar vendas/recebimentos e seus gráficos mensais, conservando posições atuais, referência e estado das expansões
- **AND** títulos/totais e quantidade de vendas SHALL permanecer disponíveis mesmo recolhidos

#### Scenario: Rejeitar seleção inválida e recriar página
- **WHEN** aplicar seleção vazia/inválida ou recriar Relatórios
- **THEN** SHALL respectivamente manter a última seleção válida com erro acessível ou iniciar no mês da referência sem persistir preferência

#### Scenario: Consultar detalhes completos
- **WHEN** expandir qualquer uma das cinco seções por teclado
- **THEN** SHALL permitir consultar todos os registros elegíveis, inclusive mais de cinco, com datas/moeda pt-BR, contatos desconhecidos identificados, ordenação e links existentes
- **AND** exportação SHALL continuar explicitamente indisponível, sem download ou transmissão

### Requirement: Cards gráficos responsivos e acessíveis

Relatórios SHALL usar paletas diferentes entre as quatro seções e distinguir fatias também por rótulos/identificação textual. SHALL manter claro/escuro, teclado, foco visível e ausência de overflow horizontal global em 1366×768 e 390×844. Texto comum SHALL ter contraste mínimo 4,5:1 e texto grande/controles essenciais 3:1; gráficos e legendas SHALL continuar legíveis sem depender de cor ou ponteiro.

#### Scenario: Consultar temas e telas suportadas
- **WHEN** alternar claro/escuro ou consultar em desktop, móvel ou zoom nativo 200%
- **THEN** cards SHALL reorganizar sem sobreposição ou corte de valores e legendas SHALL permitir leitura/rolagem local por teclado
- **AND** controles, rótulos e tabelas detalhadas SHALL permanecer acessíveis sem reduzir texto para caber artificialmente

#### Scenario: Aguardar ou falhar consulta
- **WHEN** a consulta ainda estiver carregando ou falhar
- **THEN** SHALL mostrar os estados reais existentes, sem pizzas/zeros fictícios ou dados obsoletos apresentados como resposta atual
- **AND** recarregar SHALL consultar sem emitir comandos comerciais ou buscar individualmente cada fatia
