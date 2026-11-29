# Spec Delta

## MODIFIED Requirements

### Requirement: Dados de cliente vinculados à venda

O domínio SHALL manter identificadores estáveis para vendas e parcelas e dados de cliente próprios de cada venda, com nome obrigatório e descrição opcional. CPF e telefone SHALL ser obrigatórios em vendas nativas; somente vendas importadas com proveniência SHALL admitir ausência explícita. Dados informados SHALL seguir as validações de identificação. SHALL não exigir cadastro mestre, unicidade de CPF ou consulta externa de identificação.

#### Scenario: Cadastrar duas vendas com os mesmos dados de identificação
- **WHEN** dois comandos válidos informarem os mesmos dados de cliente
- **THEN** SHALL existir uma venda distinta para cada comando aceito, com identificadores de venda e parcelas não colidentes
- **AND** descrição ausente SHALL não impedir o cadastro e os dados SHALL não ser compartilhados como cliente mestre mutável

#### Scenario: Preservar identificação desconhecida do legado
- **WHEN** importar venda conferida sem CPF ou telefone comprovado
- **THEN** SHALL preservar ausência explícita e proveniência, sem valores fictícios
- **AND** cadastro comum com a mesma ausência SHALL continuar inválido

### Requirement: CPF com formato e verificadores válidos

Cadastro e edição de vendas nativas SHALL aceitar CPF obrigatório com ou sem pontuação, exigir 11 dígitos com verificadores válidos e rejeitar sequências repetidas. Edição de importada SHALL permitir manter CPF desconhecido ou completá-lo com CPF válido, sem apagar valor conhecido. A validação SHALL ser local, sem unicidade entre vendas ou alegação de existência, titularidade ou inexistência de pessoa real.

#### Scenario: Aceitar formatos equivalentes e CPF repetido entre vendas
- **WHEN** cadastro ou edição informar CPF sintético matematicamente válido com ou sem pontuação
- **THEN** SHALL aceitar as representações equivalentes, sem bloquear por CPF já presente em outra venda
- **AND** SHALL não consultar serviços externos ou propagar alterações para outros registros

#### Scenario: Rejeitar identificação inválida sem mutação
- **WHEN** cadastro ou edição nativa informar CPF vazio, ou qualquer fluxo informar CPF com comprimento diferente de 11 dígitos, verificadores inválidos ou sequência repetida
- **THEN** SHALL retornar validação em português sem criar ou alterar venda, parcelas ou recebimentos
- **AND** SHALL não aceitar marcadores textuais sintéticos como substitutos de CPF válido nesses comandos

#### Scenario: Completar CPF legado
- **WHEN** editar importada com CPF ausente e informar CPF válido, ou tentar apagar CPF já conhecido
- **THEN** SHALL respectivamente completar o campo ou rejeitar a remoção sem mutação

### Requirement: Telefone brasileiro com DDD e comprimento válido

Cadastro e edição nativa SHALL exigir telefone brasileiro com 10 ou 11 dígitos incluindo DDD, aceitando espaços, parênteses e hífen. Edição importada SHALL permitir manter telefone desconhecido ou completá-lo com valor válido, sem apagar conhecido. SHALL não aceitar código +55, consultar serviços externos, impor lista de DDDs ou validar prefixos de fixo/celular.

#### Scenario: Aceitar telefone com ou sem formatação
- **WHEN** cadastro ou edição informar telefone sintético com 10 ou 11 dígitos, com ou sem espaços, parênteses e hífen
- **THEN** SHALL aceitar os formatos equivalentes sem exigir DDD ou prefixo pertencente a uma lista
- **AND** a aceitação SHALL não comprovar que o número existe ou não pertence a pessoa real

#### Scenario: Rejeitar telefone fora do formato
- **WHEN** informar telefone vazio em cadastro/edição nativa ou apagar conhecido, ou informar código +55, letras ou comprimento diferente de 10/11 após remover a formatação permitida
- **THEN** SHALL retornar validação em português sem mutação

#### Scenario: Manter telefone desconhecido
- **WHEN** editar nome de venda importada cujo telefone permanece desconhecido
- **THEN** SHALL permitir preservar a ausência explícita sem criar telefone fictício

### Requirement: Distribuição exata de centavos

O parcelamento nativo SHALL dividir o saldo após entrada entre N−1 futuras quando houver entrada, ou o total entre N futuras sem entrada. SHALL atribuir o quociente inteiro às futuras e um centavo adicional nas primeiras futuras até consumir o resto. A entrada SHALL conservar o valor informado. Soma das parcelas SHALL ser o total; diferença máxima de um centavo SHALL aplicar-se às futuras nativas. Reconstrução legada SHALL preservar bases comprovadas, sem redistribuí-las.

#### Scenario: Dividir cem reais em três parcelas
- **WHEN** parcelar 10.000 centavos em três parcelas sem entrada
- **THEN** SHALL gerar 3.334, 3.333 e 3.333 centavos nessa ordem
- **AND** a soma SHALL ser 10.000 centavos

#### Scenario: Entrada com valor diferente das parcelas futuras
- **WHEN** cadastrar R$ 2.000,00 em 10 parcelas com entrada de R$ 500,00
- **THEN** a parcela 1 SHALL manter R$ 500,00, seguida de seis de R$ 166,67 e três de R$ 166,66
- **AND** SHALL conservar R$ 2.000,00 no total, sem redistribuir centavos para a entrada

#### Scenario: Bases históricas diferentes do parcelamento padrão
- **WHEN** reconstruir legado com bases positivas comprovadas de 2.000 e 8.000 centavos
- **THEN** SHALL conservar ambas e total-base 10.000, sem transformá-las em duas de 5.000

### Requirement: Datas civis e vencimentos mensais

O domínio SHALL tratar datas como dias civis válidos de 0001-01-01 a 9999-12-31. Venda SHALL não ser futura à referência. Em venda nativa, entrada SHALL vencer e ser paga na data da venda; futuras SHALL vencer no mês seguinte no dia original ou último dia disponível, preservando dia-base e rejeitando calendário irrepresentável. Reconstrução legada SHALL preservar vencimentos comprovados e permitir data de recebimento desconhecida, sem inferir data pela venda ou vencimento.

#### Scenario: Preservar dia-base após fevereiro
- **WHEN** gerar três parcelas sem entrada para venda em 31/01/2027
- **THEN** SHALL produzir vencimentos em 28/02/2027, 31/03/2027 e 30/04/2027
- **AND** em ano bissexto fevereiro SHALL admitir o dia 29 sem deslocar março

#### Scenario: Vencer a entrada no dia da venda
- **WHEN** gerar quatro parcelas no total com entrada em venda de 31/01/2027
- **THEN** a parcela 1 SHALL vencer e estar Paga em 31/01/2027, e as parcelas 2 a 4 SHALL vencer em 28/02, 31/03 e 30/04/2027

#### Scenario: Rejeitar datas inválidas e preservar o dia entre fusos
- **WHEN** validar 29/02/2027, venda posterior à referência ou parcelamento nativo cujas futuras ultrapassem 9999
- **THEN** SHALL rejeitar sem mutação
- **AND** parse, comparação e apresentação de data válida SHALL preservar seu dia em fusos distintos

#### Scenario: Não contar entrada como mês futuro
- **WHEN** cadastrar em novembro/9999 uma venda em duas parcelas com entrada e referência que admita a data
- **THEN** SHALL aceitar o calendário com entrada no dia da venda e única futura em dezembro/9999
- **AND** exigir mais uma futura além do calendário SHALL rejeitar o cadastro

#### Scenario: Preservar calendário legado sem inventar datas
- **WHEN** importar calendário irregular com datas-base comprovadas e pagamento sem data
- **THEN** SHALL conservar vencimentos e ausência da data recebida; data de venda/vencimento ausente SHALL bloquear a carga

### Requirement: Entrada como primeira parcela paga

Entrada SHALL representar parcela 1 Paga, incluída nas N parcelas/pagas, reduzir saldo futuro e contribuir ao pago uma vez, sem nova cobrança. Entrada nativa SHALL exigir valor/forma válidos e data da venda. Entrada importada SHALL exigir valor comprovado igual à sua base e proveniência; data/forma podem ser desconhecidas. Data conhecida da entrada SHALL coincidir com a venda. Somente entrada datada SHALL contribuir ao período de sua data.

#### Scenario: Conciliar venda com entrada
- **WHEN** cadastrar venda de R$ 2.000,00 em 10x com R$ 200,00 de entrada
- **THEN** SHALL obter dez parcelas: uma entrada Paga de R$ 200,00 e nove futuras de R$ 200,00
- **AND** SHALL resultar em pago R$ 200,00, saldo R$ 1.800,00, 1/10 paga e recebimento de R$ 200,00 na data da venda uma vez

#### Scenario: Validar forma e ausência de entrada
- **WHEN** cadastrar entrada nativa sem forma aceita ou com data diferente da venda
- **THEN** SHALL rejeitar o cadastro sem mutação
- **AND** sem entrada SHALL não inventar data ou forma de recebimento, e todas as N parcelas SHALL iniciar pendentes

#### Scenario: Entrada legada sem data ou forma
- **WHEN** importar entrada comprovada com valor exato e data/forma desconhecidas
- **THEN** SHALL liquidar parcela 1 e contar seu valor uma vez no pago e no histórico sem data, sem atribuir mês

### Requirement: Resumos globais e períodos civis explícitos

Projeções SHALL somar saldo/atraso apenas de Ativas e contar Ativas, inclusive quitadas, nos indicadores operacionais. Vendas do período SHALL ser Ativas com data da venda no intervalo inclusivo, em ordem de origem. Recebimentos datados de todos os status SHALL integrar seu período uma vez. Sem data SHALL ficar fora de mês/intervalo/série diária e em total separado não mensal. Busca SHALL não alterar resumos; alocações/entrada SHALL não duplicar recebimentos.

#### Scenario: Conciliar mês e universos
- **WHEN** consultar mês com entrada no primeiro dia, lote no último, recebimentos fora do mês e vendas quitadas
- **THEN** SHALL incluir as duas bordas nos recebimentos e excluir os valores externos
- **AND** SHALL contar Ativas quitadas entre cadastradas, não incluir futuras ou entrada paga nos valores em atraso e não alterar totais ao filtrar listas
- **AND** a entrada SHALL contribuir uma vez, mesmo visível no resumo e na tabela de parcelas

#### Scenario: Preservar recebimento histórico após inativar
- **WHEN** uma venda com pagamento no mês for inativada ou marcada Prejuízo
- **THEN** saldo, atraso, contagem e valor de vendas operacionais SHALL excluir a venda
- **AND** recebimento efetivamente registrado SHALL continuar incluído uma vez no mês de sua data, sem estorno fictício

#### Scenario: Consultar coleção vazia e intervalo inválido
- **WHEN** consultar projeções sem vendas
- **THEN** os totais e contagens SHALL ser zero e as coleções SHALL ser vazias
- **AND** uma consulta de intervalo invertido ou com data inválida SHALL retornar erro de validação, sem interpretação silenciosa

#### Scenario: Separar vendas e recebimentos em período com status mistos
- **WHEN** consultar intervalo com Ativas abertas e quitadas, Inativas e Prejuízo, incluindo vendas e recebimentos em ambas as bordas e fora do intervalo
- **THEN** a coleção de vendas SHALL conter somente Ativas vendidas dentro do intervalo, abertas ou quitadas, na ordem de origem
- **AND** recebimentos datados de qualquer status dentro do intervalo SHALL contribuir uma vez, mesmo quando a venda tiver data fora do intervalo
- **AND** recebimentos externos e sem data SHALL não contribuir e a consulta SHALL preservar todas as vendas, parcelas e recebimentos originais

#### Scenario: Consultar período sem vendas Ativas e com recebimentos
- **WHEN** todas as vendas do intervalo forem Inativas ou Prejuízo e houver recebimentos aceitos datados no intervalo
- **THEN** a coleção de vendas SHALL ser vazia e o recebido SHALL manter a soma exata desses recebimentos
- **AND** a consulta SHALL não reativar, excluir ou modificar contratos para produzir a resposta

#### Scenario: Valor conhecido sem data e forma desconhecida com data
- **WHEN** houver 11.000 recebidos sem data e 7.000 datados no mês com forma desconhecida
- **THEN** mensal e série SHALL incluir somente 7.000, e total histórico sem data SHALL incluir somente 11.000
- **AND** ambos SHALL participar do pago/saldo e da verificação de existência de recebimentos para elegibilidade do total de Prejuízo

## ADDED Requirements

### Requirement: Reconstrução legada com proveniência e histórico imutável

Somente importação conferida SHALL reconstruir legado com bases/calendário históricos,
identificação incompleta e recebimentos de valor conhecido com data/forma desconhecidas.
SHALL preservar proveniência, IDs, alocações e reconciliação, inclusive quitadas.
Histórico importado SHALL não aceitar correção Individual; novos comandos SHALL
continuar completos e sequenciais sobre a primeira parcela pendente.

#### Scenario: Pago de valor conhecido reconcilia sem metadados inventados
- **WHEN** importar base 10.000 liquidada por 11.000 sem data/forma e outra base pendente 5.000
- **THEN** SHALL resultar em acréscimo 1.000, pago 11.000, saldo 5.000 e uma de duas pagas
- **AND** SHALL rejeitar valor desconhecido, pagamento parcial ou dupla liquidação

#### Scenario: Preservar posições pagas históricas
- **WHEN** a preparação comprovar uma parcela posterior paga e uma anterior pendente
- **THEN** SHALL conservar as alocações comprovadas sem simular comandos de baixa fora da sequência
- **AND** nova baixa SHALL continuar elegível somente à primeira pendente

#### Scenario: Tentativa de alterar recebimento importado
- **WHEN** solicitar correção Individual de entrada ou histórico importados
- **THEN** SHALL rejeitar sem alterar identidade, valor, metadados, saldo ou revisão
