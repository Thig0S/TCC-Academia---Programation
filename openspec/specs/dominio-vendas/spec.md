# dominio-vendas Specification

## Purpose

Definir o comportamento financeiro demonstrativo de vendas e parcelas, permitindo que consultas e comandos internos compartilhem datas, valores e projeções reconciliáveis sem depender da interface.

## Requirements

### Requirement: Status administrativo independente da situação financeira

Cada venda SHALL ter status Ativo, Inativo ou Prejuízo, inicialmente Ativo, independente da situação financeira derivada. As únicas transições permitidas SHALL ser Ativo→Inativo, Ativo→Prejuízo com saldo aberto, Inativo→Ativo e Prejuízo→Ativo. Transição direta Inativo↔Prejuízo SHALL ser rejeitada; solicitar o status atual novamente SHALL ser aceito como no-op idempotente, sem mutação.

#### Scenario: Marcar e reabrir prejuízo
- **WHEN** uma venda Ativa com parcelas pendentes for marcada Prejuízo e depois reaberta
- **THEN** SHALL passar de Ativo para Prejuízo e retornar a Ativo preservando ID, parcelas, vencimentos e recebimentos
- **AND** a situação de atraso ou quitação SHALL continuar derivada, sem inferir Prejuízo automaticamente

#### Scenario: Reativar venda Inativa
- **WHEN** uma venda Inativa for reativada
- **THEN** SHALL voltar a Ativo e à coleção normal correspondente ao saldo, preservando o mesmo ID
- **AND** parcelas, recebimentos e valores SHALL permanecer inalterados

#### Scenario: Rejeitar transição direta entre Inativo e Prejuízo
- **WHEN** for solicitada transição direta Inativo→Prejuízo ou Prejuízo→Inativo
- **THEN** SHALL rejeitar a solicitação sem alterar status, parcelas, recebimentos ou projeções

#### Scenario: Repetir o status atual
- **WHEN** for solicitado novamente o status administrativo que a venda já possui
- **THEN** SHALL aceitar a solicitação como no-op idempotente
- **AND** SHALL preservar integralmente o registro e não duplicar efeitos nas projeções

#### Scenario: Recusar prejuízo em venda quitada
- **WHEN** a venda não tiver parcelas pendentes e a pessoa solicitar Prejuízo
- **THEN** SHALL rejeitar a mudança sem alterar o registro

### Requirement: Dados de cliente vinculados à venda

O domínio SHALL manter identificadores estáveis para vendas e parcelas e dados de
cliente próprios de cada venda, com nome obrigatório e descrição opcional. CPF e
telefone SHALL ser obrigatórios em vendas nativas; somente vendas importadas com
proveniência SHALL admitir ausência explícita. Dados informados SHALL seguir as
validações de identificação. SHALL não exigir cadastro mestre, unicidade de CPF ou
consulta externa de identificação.

#### Scenario: Cadastrar duas vendas com os mesmos dados de identificação
- **WHEN** dois comandos válidos informarem os mesmos dados de cliente
- **THEN** SHALL existir uma venda distinta para cada comando aceito, com identificadores de venda e parcelas não colidentes
- **AND** descrição ausente SHALL não impedir o cadastro e os dados SHALL não ser compartilhados como cliente mestre mutável

#### Scenario: Preservar identificação desconhecida do legado
- **WHEN** importar venda conferida sem CPF ou telefone comprovado
- **THEN** SHALL preservar ausência explícita e proveniência, sem valores fictícios
- **AND** cadastro comum com a mesma ausência SHALL continuar inválido

### Requirement: CPF com formato e verificadores válidos

Cadastro e edição de vendas nativas SHALL aceitar CPF obrigatório com ou sem
pontuação, exigir 11 dígitos com verificadores válidos e rejeitar sequências repetidas.
Edição de importada SHALL permitir manter CPF desconhecido ou completá-lo com CPF
válido, sem apagar valor conhecido. A validação SHALL ser local, sem unicidade entre
vendas ou alegação de existência, titularidade ou inexistência de pessoa real.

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

Cadastro e edição nativa SHALL exigir telefone brasileiro com 10 ou 11 dígitos
incluindo DDD, aceitando espaços, parênteses e hífen. Edição importada SHALL permitir
manter telefone desconhecido ou completá-lo com valor válido, sem apagar conhecido.
SHALL não aceitar código +55, consultar serviços externos, impor lista de DDDs ou
validar prefixos de fixo/celular.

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

### Requirement: Edição limitada aos dados do cliente

Após cadastro, a edição SHALL permitir somente nome, CPF, telefone e descrição da venda selecionada em qualquer situação, inclusive Quitada. SHALL preservar ID, data da venda, valor total, entrada, parcelas, recebimentos e todos os derivados financeiros. Alterações SHALL não se propagar para outras vendas.

#### Scenario: Corrigir cliente em qualquer situação financeira
- **WHEN** editar dados válidos do cliente em venda sem recebimentos, com entrada, com parcelas pagas ou quitada
- **THEN** SHALL atualizar somente os quatro campos autorizados da venda selecionada
- **AND** IDs, data da venda, total, existência/valor/data/forma da entrada, quantidade/valores/vencimentos das parcelas, pagamentos e resumos SHALL permanecer inalterados
- **AND** outra venda com o mesmo CPF SHALL permanecer inalterada

#### Scenario: Preservar histórico diante de tentativa de edição financeira
- **WHEN** uma tentativa de edição pretender modificar data da venda, total, entrada, parcelamento ou pagamentos existentes, mesmo antes de qualquer recebimento
- **THEN** SHALL não efetivar nenhuma alteração financeira ou temporal pela edição
- **AND** registrar novo pagamento permitido SHALL continuar sendo operação distinta da edição de cliente, sem autorização para editar recebimentos anteriores

### Requirement: Valores financeiros seguros e limites do parcelamento

 O domínio SHALL aceitar somente centavos inteiros seguros, total positivo e N inteiro seguro: mínimo 1 sem entrada e 2 com entrada. Entrada presente SHALL ser positiva e menor que o total. A quantidade de parcelas futuras (N sem entrada, N−1 com entrada) SHALL não superar o saldo em centavos. SHALL rejeitar parcelas inferiores a um centavo, resultados/somas inseguras e cadastro já quitado, sem teto comercial arbitrário.

#### Scenario: Rejeitar entrada integral e valores inválidos
- **WHEN** informar entrada igual/superior ao total, negativa ou zero quando presente, total não positivo, centavos fracionários, N inválido ou mais parcelas futuras que centavos do saldo
- **THEN** SHALL retornar validação sem criar venda, parcela ou recebimento
- **AND** entrada com N=1 SHALL ser rejeitada; sem entrada N=1 SHALL continuar permitido se os demais dados forem válidos

#### Scenario: Aceitar o mínimo com entrada
- **WHEN** cadastrar total de dois centavos, entrada de um centavo e N=2, com datas e forma válidas
- **THEN** SHALL gerar uma parcela de um centavo paga e outra de um centavo pendente

#### Scenario: Rejeitar overflow do conjunto
- **WHEN** uma operação individualmente válida causar soma de centavos fora dos inteiros seguros em alguma projeção do conjunto
- **THEN** SHALL rejeitar a operação sem publicar estado com totais imprecisos

### Requirement: Distribuição exata de centavos

O parcelamento nativo SHALL dividir o saldo após entrada entre N−1 futuras quando
houver entrada, ou o total entre N futuras sem entrada. SHALL atribuir o quociente
inteiro às futuras e um centavo adicional nas primeiras futuras até consumir o resto.
A entrada SHALL conservar o valor informado. A soma das parcelas SHALL ser o total;
diferença máxima de um centavo SHALL aplicar-se às futuras nativas. Reconstrução
legada SHALL preservar bases comprovadas, sem redistribuí-las.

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

### Requirement: Total efetivo com acréscimo externo

O valor-base da venda e de cada parcela SHALL permanecer imutável. Para pagamento individual, valor efetivo SHALL ser ao menos o valor-base da parcela; total efetivo da venda SHALL somar os acréscimos aceitos ao total-base, sem calcular juros ou gerar crédito residual.

#### Scenario: Receber com acréscimo
- **WHEN** uma parcela-base de R$ 100,00 for paga por R$ 110,00
- **THEN** SHALL registrar acréscimo de R$ 10,00, aumentar o total efetivo da venda em R$ 10,00 e o recebido em R$ 110,00
- **AND** parcelas futuras e seus valores-base SHALL permanecer inalterados

### Requirement: Datas civis e vencimentos mensais

O domínio SHALL tratar datas como dias civis válidos de 0001-01-01 a 9999-12-31.
Venda SHALL não ser futura à referência. Em venda nativa, entrada SHALL vencer e ser
paga na data da venda; futuras SHALL vencer no mês seguinte no dia original ou último
dia disponível, preservando dia-base e rejeitando calendário irrepresentável.
Reconstrução legada SHALL preservar vencimentos comprovados e permitir data de
recebimento desconhecida, sem inferir data pela venda ou vencimento.

#### Scenario: Preservar dia-base após fevereiro
- **WHEN** gerar três parcelas sem entrada para venda em 31/01/2027
- **THEN** SHALL produzir vencimentos em 28/02/2027, 31/03/2027 e 30/04/2027
- **AND** em ano bissexto fevereiro SHALL admitir o dia 29 sem deslocar março

#### Scenario: Vencer a entrada no dia da venda
- **WHEN** gerar quatro parcelas no total com entrada em venda de 31/01/2027
- **THEN** a parcela 1 SHALL vencer e estar Paga em 31/01/2027, e as parcelas 2 a 4 SHALL vencer em 28/02, 31/03 e 30/04/2027

#### Scenario: Rejeitar datas inválidas e preservar o dia entre fusos
- **WHEN** validar 29/02/2027, venda posterior à referência ou parcelamento cujas futuras ultrapassem 9999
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

Entrada nativa SHALL exigir valor/forma válidos e data da venda. Entrada SHALL
representar parcela 1 Paga, incluída nas N parcelas/pagas, reduzir saldo futuro e
contribuir ao pago uma vez, sem nova cobrança. Entrada importada SHALL exigir valor
comprovado igual à sua base e proveniência; data/forma podem ser desconhecidas. Data
conhecida da entrada SHALL coincidir com a venda. Somente entrada datada SHALL
contribuir ao período de sua data.

#### Scenario: Conciliar venda com entrada
- **WHEN** cadastrar venda de R$ 2.000,00 em 10x com R$ 200,00 de entrada
- **THEN** SHALL obter dez parcelas: uma entrada Paga de R$ 200,00 e nove futuras de R$ 200,00
- **AND** SHALL resultar em pago R$ 200,00, saldo R$ 1.800,00, 1/10 paga e recebimento de R$ 200,00 na data da venda uma vez

#### Scenario: Validar forma e ausência de entrada
- **WHEN** houver entrada sem forma aceita ou com data diferente da venda
- **THEN** SHALL rejeitar o cadastro sem mutação
- **AND** sem entrada SHALL não inventar data ou forma de recebimento, e todas as N parcelas SHALL iniciar pendentes

#### Scenario: Entrada legada sem data ou forma
- **WHEN** importar entrada comprovada com valor exato e data/forma desconhecidas
- **THEN** SHALL liquidar parcela 1 e contar seu valor uma vez no pago e no histórico sem data, sem atribuir mês

### Requirement: Classificação derivada de parcelas e vendas

Uma parcela SHALL ser Paga quando liquidada; pendente anterior à referência SHALL ser Atrasado; entre referência e +7 dias inclusive, Próximos dias; depois, Aberto. Uma venda SHALL ser Quitada se não houver pendentes; senão Atrasada se houver atraso; senão Próximos dias se houver parcela nessa janela; senão Em aberto. Status administrativo SHALL ser independente dessas situações.

#### Scenario: Cobrir bordas de vencimento e precedência
- **WHEN** classificar parcelas pendentes vencendo ontem, hoje, em +7 e em +8 dias
- **THEN** SHALL obter Atrasado, Próximos dias, Próximos dias e Aberto, respectivamente
- **AND** uma parcela paga SHALL permanecer Paga independentemente do vencimento
- **AND** uma venda com atraso e parcela próxima SHALL ser Atrasada

#### Scenario: Separar abertas de quitadas
- **WHEN** consultar vendas Ativas com saldo positivo e vendas Ativas com saldo zero
- **THEN** a projeção normal de abertas SHALL incluir somente Ativas de saldo positivo, mesmo Atrasadas ou Próximos dias
- **AND** Ativas quitadas SHALL aparecer somente na projeção de quitadas, preservando dados e parcelas
- **AND** Inativas e Prejuízo SHALL conservar sua situação financeira no detalhe, mas permanecer fora das duas coleções normais

### Requirement: Saldos e próximo vencimento reconciliáveis

O domínio SHALL derivar total pago dos recebimentos efetivos aceitos, incluindo uma vez o da entrada e nunca somando novamente entrada ou alocações. Saldo SHALL igualar a soma dos valores-base pendentes e ao total efetivo menos o pago. Quantidade paga SHALL contar parcelas liquidadas, inclusive entrada. Próximo vencimento SHALL ser a menor data pendente, inclusive vencida, ou ausência explícita sem pendências.

#### Scenario: Liquidar duas parcelas com entrada prévia
- **WHEN** uma venda de R$ 2.000,00 em 10x, entrada de R$ 200,00 já paga, receber as parcelas 2 e 3 num lote de R$ 400,00
- **THEN** SHALL resultar em pago R$ 600,00, saldo R$ 1.400,00 e 3/10 pagas
- **AND** SHALL contar o lote uma única vez e usar a parcela 4 como próximo vencimento

#### Scenario: Corrigir acréscimo sem alterar saldo-base
- **WHEN** corrigir pagamento de R$ 110,00 para R$ 105,00 em parcela-base de R$ 100,00
- **THEN** o total efetivo SHALL reduzir R$ 5,00, o recebido SHALL reduzir R$ 5,00 e o saldo das demais pendentes SHALL permanecer igual
- **AND** a identidade da parcela e do pagamento SHALL permanecer estável

### Requirement: Resumos globais e períodos civis explícitos

Projeções SHALL somar saldo/atraso apenas de Ativas e contar Ativas, inclusive
quitadas, nos indicadores operacionais. Vendas do período SHALL ser Ativas com data
da venda no intervalo inclusivo, em ordem de origem. Recebimentos datados de todos os
status SHALL integrar seu período uma vez. Sem data SHALL ficar fora de mês/intervalo/
série diária e em total separado não mensal. Busca SHALL não alterar resumos;
alocações/entrada SHALL não duplicar recebimentos.

#### Scenario: Conciliar mês e universos
- **WHEN** consultar mês com entrada no primeiro dia, lote no último, recebimentos fora do mês e vendas quitadas
- **THEN** SHALL incluir as duas bordas nos recebimentos e excluir os valores externos ao período
- **AND** SHALL contar Ativas quitadas entre cadastradas, não incluir futuras ou entrada paga nos valores em atraso e não alterar totais ao filtrar listas
- **AND** a entrada SHALL contribuir uma vez, mesmo visível no resumo e na tabela de parcelas

#### Scenario: Preservar recebimento histórico após inativar
- **WHEN** uma venda com pagamento no mês for inativada ou marcada Prejuízo
- **THEN** saldo, atraso, contagem e valor de vendas operacionais SHALL excluir a venda
- **AND** recebimento efetivamente registrado SHALL continuar incluído uma vez no mês de sua data, sem estorno fictício

#### Scenario: Consultar coleção vazia e intervalo inválido
- **WHEN** consultar projeções sem vendas
- **THEN** os totais e contagens SHALL ser zero e as coleções SHALL ser vazias
- **AND** um intervalo de consulta invertido ou com data inválida SHALL retornar erro de validação, sem interpretação silenciosa

#### Scenario: Separar vendas e recebimentos em período com status mistos
- **WHEN** consultar intervalo com Ativas abertas e quitadas, Inativas e Prejuízo, incluindo vendas e recebimentos em ambas as bordas e fora do intervalo
- **THEN** a coleção de vendas SHALL conter somente Ativas vendidas dentro do intervalo, abertas ou quitadas, na ordem de origem
- **AND** recebimentos de qualquer status dentro do intervalo SHALL contribuir uma vez, mesmo quando a venda tiver data fora do intervalo
- **AND** recebimentos externos SHALL não contribuir e a consulta SHALL preservar todas as vendas, parcelas e recebimentos originais

#### Scenario: Consultar período sem vendas Ativas e com recebimentos
- **WHEN** todas as vendas do intervalo forem Inativas ou Prejuízo e houver recebimentos aceitos no intervalo
- **THEN** a coleção de vendas SHALL ser vazia e o recebido SHALL manter a soma exata desses recebimentos
- **AND** a consulta SHALL não reativar, excluir ou modificar contratos para produzir a resposta

#### Scenario: Valor conhecido sem data e forma desconhecida com data
- **WHEN** houver 11.000 recebidos sem data e 7.000 datados no mês com forma desconhecida
- **THEN** mensal e série SHALL incluir somente 7.000, e total histórico sem data SHALL incluir somente 11.000
- **AND** ambos SHALL participar do pago/saldo e da verificação de existência de recebimentos para elegibilidade do total de Prejuízo

### Requirement: Reconstrução independente de tentativas rejeitadas

A reconstrução SHALL permitir uma tentativa válida após rejeitar histórico de entrada inconsistente, sem estado residual da falha. A tentativa rejeitada SHALL não alterar dados de entrada nem conjunto anteriormente aceito; a tentativa válida SHALL preservar identidade e reconciliação financeira.

#### Scenario: Rejeitar entrada divergente e reconstruir entrada exata em seguida
- **WHEN** um consumidor tentar reconstruir venda-base de 20.000 centavos em duas parcelas de 10.000 com entrada recebida de 10.000 e alocação de 9.999, e em seguida reconstruir a versão válida com alocação de 10.000 na mesma referência civil
- **THEN** a primeira tentativa SHALL falhar com categoria de validação, código `historico-invalido` e campo `recebimentos.alocacoes`, sem disponibilizar venda nem normalizar a alocação
- **AND** a segunda SHALL produzir venda com base e efetivo de 20.000, recebido de 10.000, saldo de 10.000 e 1/2 paga, preservando IDs e origem da entrada
- **AND** incluir a venda válida em conjunto candidato e consultar o período da entrada SHALL contar os 10.000 uma única vez e preservar o conjunto anterior e os dados de ambas as tentativas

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
