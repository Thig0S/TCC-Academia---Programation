# integracao-local-vendas Specification

## Purpose

Permitir consultar e confirmar vendas pela interface sobre a API local persistida,
preservando precisão, revisão observada e conferência explícita quando o resultado é incerto.

## Requirements

### Requirement: Modo local explícito e isolado

A aplicação SHALL oferecer modo local persistido por configuração separada do
demonstrativo padrão. Falha da API SHALL não ativar demonstração, apagar SQLite ou
inserir seed. Modo local SHALL identificar base local, referência e necessidade de
autorização/homologação próprias para dados reais, sem afirmar que toda base é
sintética ou operacionalmente aprovada. SHALL não exigir login humano; demo/testes
SHALL permanecer sintéticos e independentes da base importada.

#### Scenario: Abrir banco vazio sem inventar registros
- **WHEN** abrir modo local com banco preparado vazio
- **THEN** SHALL consultar a API e apresentar vazio somente após sucesso
- **AND** SHALL não copiar dados do modo demonstrativo ou criar registros por consulta

#### Scenario: Preservar dados e renovar referência
- **WHEN** cadastrar no modo local, recarregar o browser e reiniciar API no mesmo banco
- **THEN** SHALL recuperar IDs, histórico e revisão persistidos, sem seed ou reset
- **AND** a recarga SHALL renovar o dia civil da referência, mantendo-o fixo até nova abertura

#### Scenario: Identificar base legada sem declarar homologação
- **WHEN** abrir o modo local com lote previamente importado
- **THEN** SHALL identificar persistência local e limites sem dizer que os dados são necessariamente fictícios ou aprovados
- **AND** demo separado SHALL continuar sem consultar API ou conter dados do lote

### Requirement: Conexão intermediada sem credencial no browser

O modo local SHALL usar proxy de desenvolvimento somente em loopback, com segredo
técnico fornecido por ambiente ao processo servidor e destino fixo da API local.
Credencial SHALL não ser publicada em bundle, browser, URL, resposta, storage ou logs.
CORS da API SHALL permanecer desabilitado; a ponte SHALL não aceitar destino arbitrário.

#### Scenario: Encaminhar chamada da mesma origem
- **WHEN** a interface local enviar requisição comercial admitida pelo proxy
- **THEN** SHALL encaminhar ao contrato `/api/v1` com a credencial técnica apenas no trecho servidor→API
- **AND** query, IDs, corpo, status e valores SHALL ser preservados sem retry

#### Scenario: Recusar configuração inválida
- **WHEN** faltar segredo, seu formato for inválido ou a porta upstream não for válida
- **THEN** SHALL impedir a execução local antes de encaminhar operações
- **AND** diagnóstico SHALL não ecoar valores de configuração

#### Scenario: Credencial não corresponde à API
- **WHEN** proxy configurado com segredo de formato válido encaminhar à API configurada com outro segredo
- **THEN** SHALL apresentar a recusa de acesso local sem executar comando comercial
- **AND** SHALL não pedir conta/senha humana nem publicar qualquer das credenciais

### Requirement: Proveniência obrigatória antes de encaminhar

O proxy SHALL admitir operações apenas com Host único `127.0.0.1:<porta-da-interface>`
e `Sec-Fetch-Site: same-origin`. `VendasLocal__PortaInterface` SHALL aceitar somente
inteiro de 1024 a 65535 e usar 4200 como padrão. Origin presente SHALL corresponder
exatamente a `http://127.0.0.1:<porta-da-interface>`, obrigatório nos comandos.
Selecionar outra porta SHALL não admitir hosts/origens externos, wildcard nem alterar
o destino/endereço da API. Headers duplicados/contraditórios, origem null/externa ou
Fetch Metadata ausente SHALL ser recusados antes de encaminhar ou injetar credencial.
Apenas GET, POST e PUT comerciais SHALL ser encaminhados.

#### Scenario: Negar origem web indevida
- **WHEN** houver Host indevido/duplicado, Origin externo/null/duplicado ou Sec-Fetch-Site ausente, cross-site, same-site ou none
- **THEN** SHALL recusar com resposta genérica sem encaminhamento nem alteração de revisão
- **AND** SHALL não aceitar autorização fornecida pelo chamador como bypass da proteção

#### Scenario: Exigir origem em comandos e negar canais alternativos
- **WHEN** comando não tiver Origin válido, ou houver OPTIONS/upgrade/tentativa de alvo arbitrário
- **THEN** SHALL não encaminhar a operação à API nem fornecer credencial ou CORS permissivo
- **AND** recusa SHALL não depender de executar o corpo comercial

#### Scenario: Configurar porta alternativa sem relaxar loopback
- **WHEN** o listener local e o gate forem configurados com uma porta de interface válida diferente de 4200
- **THEN** Host e Origin SHALL ser validados exatamente para `127.0.0.1` e a porta configurada
- **AND** origens externas e valores inválidos SHALL continuar recusados, e o alvo da API SHALL permanecer independente

### Requirement: Transporte estrito de desconhecidos legados

Cliente local SHALL preservar proveniência e nulls autorizados em CPF/telefone e
data/forma importadas, sem reconstruir finanças no browser. SHALL aceitar a origem
histórica importada e seção/total sem data documentados, rejeitando enum, tipo ou
nulabilidade incompatíveis. Dados nativos SHALL continuar completos.

#### Scenario: Mapear entrada e histórico incompletos
- **WHEN** receber entrada importada sem forma e histórico importado sem data com valores exatos
- **THEN** SHALL manter os valores/proveniências/ausências nos modelos de leitura e não confundir parcelas pagas com pendentes

#### Scenario: Desconhecido indevido na resposta nativa
- **WHEN** resposta nativa violar as regras de identificação/data/forma ou enum conhecido
- **THEN** SHALL recusar o contrato e apresentar falha, nunca completar por dedução ou ativar seed

#### Scenario: Novo comando com resposta perdida
- **WHEN** pagamento novo de parcela legada for enviado e perder resposta
- **THEN** SHALL manter o protocolo de confirmação incerta, rascunho e conferência explícita sem reenvio automático

### Requirement: Precisão do transporte e referência estável

O cliente SHALL preservar revisão como texto decimal canônico no intervalo long não
negativo, dinheiro como inteiro seguro em centavos, datas civis ISO e enums explícitos.
IDs SHALL permanecer opacos, sem trim ou dupla decodificação. Cada chamada SHALL usar
a referência fixa da sessão; mês selecionado SHALL não alterá-la.

#### Scenario: Transportar revisão grande, IDs e bordas civis
- **WHEN** transportar revisão `9007199254740993` ou `9223372036854775807`, ID com barras/reservados/Unicode e datas válidas 0001–9999
- **THEN** SHALL conservar valores literalmente, inclusive em resumos aninhados
- **AND** SHALL não converter revisão para number ou datas para instantes UTC

#### Scenario: Recusar resposta incompatível
- **WHEN** resposta tiver revisão numérica, dinheiro fracionário/inseguro, data impossível, enum desconhecido ou estrutura obrigatória ausente
- **THEN** SHALL não publicar os dados como consulta/sucesso válido
- **AND** após comando enviado sem representação confirmada confiável SHALL iniciar conferência de resultado incerto

#### Scenario: Atravessar meia-noite ou mudar mês
- **WHEN** sessão atravessar meia-noite ou pessoa selecionar outro mês de relatório
- **THEN** SHALL manter referência original em todas as consultas e confirmações
- **AND** nova abertura SHALL capturar novo dia local sem apagar negócios persistidos

### Requirement: Consultas integrais com apresentação local

A interface local SHALL consumir quatro coleções completas, detalhe, Visão Geral
consolidada e relatório mensal da API. Busca, situação, ordenação e paginação SHALL
operar sobre a coleção recebida, sem mutação. Saldos, situações financeiras, universos,
resumos e série mensal SHALL vir da API sem novo cálculo financeiro no cliente.

#### Scenario: Consultar telas e filtrar coleção completa
- **WHEN** consultar Abertas/Quitadas/Inativas/Prejuizo, aplicar busca/ordenação e percorrer 11 ou 21 resultados
- **THEN** SHALL preservar semântica/rotas existentes, todos os registros elegíveis e páginas de até dez
- **AND** SHALL não limitar indicadores ao filtro nem exigir consultas por venda para montar o painel

#### Scenario: Conferir painel e mês
- **WHEN** consultar Visão Geral e alternar mês no relatório com entrada, individual e histórico em lote sintético
- **THEN** SHALL apresentar resultados consolidados da API, sem dupla contagem, recálculo de dívida ou fan-out por venda
- **AND** SHALL manter cinco seções do dashboard, série diária completa e posições na referência

### Requirement: Leitura assíncrona sem publicação obsoleta

Consultas SHALL distinguir inicial/carregando/pronto/erro/registro ausente. Vazio SHALL
existir apenas após sucesso; erro físico ou de transporte SHALL não virar vazio/404.
Trocar ID/mês ou invalidar dados SHALL impedir publicação de resposta anterior como
atual. Dados antigos retidos SHALL ser identificados e não habilitar confirmação.

#### Scenario: Receber respostas fora de ordem
- **WHEN** trocar ID ou mês e a consulta anterior terminar depois da atual
- **THEN** SHALL publicar apenas dados da seleção/referência e geração atuais
- **AND** SHALL não mostrar dados do ID anterior no novo detalhe nem substituir relatório pelo mês anterior

#### Scenario: Distinguir inexistência de indisponibilidade
- **WHEN** detalhe retornar código contratual de venda ausente, ou armazenamento/HTTP falhar
- **THEN** SHALL apresentar respectivamente Venda não encontrada com retorno, ou falha com ação de recarregar
- **AND** SHALL não exibir coleção vazia como se a API tivesse respondido com sucesso

### Requirement: Comandos com revisão observada e confirmação única

A interface SHALL enviar os cinco comandos existentes uma vez por confirmação,
com referência, revisão observada na preparação e alvo explícito. SHALL impedir
confirmações concorrentes na aba enquanto houver envio e não reenviar automaticamente.
Sucesso SHALL exigir resposta confirmada; abrir/preparar/cancelar antes de enviar
SHALL não executar comando.

#### Scenario: Confirmar operações sem duplicar requisição
- **WHEN** confirmar cadastro, edição de cliente, status, baixa ou correção e repetir acionamento durante envio
- **THEN** SHALL enviar somente uma requisição para a confirmação em andamento
- **AND** SHALL preservar regras/no-ops, identidade e contrato da API, sem atualização financeira otimista

#### Scenario: Enviar revisão antiga sem renovação silenciosa
- **WHEN** outro consumidor gravar após preparar o rascunho ou abrir o detalhe
- **THEN** SHALL enviar a revisão originalmente observada e apresentar conflito sem retry
- **AND** SHALL conservar rascunho/alvo, exigir leitura e confirmação novas, sem mover baixa para a próxima parcela

#### Scenario: Navegar durante confirmação
- **WHEN** navegar ou fechar modal depois de enviar um comando ainda pendente
- **THEN** SHALL continuar acompanhando seu resultado na aba sem nova requisição
- **AND** SHALL não afirmar rollback pela navegação ou liberar outra confirmação antes de conhecer o resultado

### Requirement: Atualização após sucesso sem repetir escrita

Após resposta confirmada, a interface SHALL conservar detalhe/revisão recebidos e
invalidar consultas dependentes. Erro na atualização posterior SHALL ser distinguido
do resultado da escrita. Resposta de leitura anterior SHALL não sobrescrever o estado
confirmado e nenhuma falha de atualização SHALL disparar novo comando.

#### Scenario: Confirmar e falhar ao atualizar relatório
- **WHEN** pagamento confirmar e a consulta posterior falhar
- **THEN** SHALL comunicar pagamento confirmado e falha de atualização separadamente
- **AND** SHALL permitir recarregar consultas, nunca reenviar pagamento para corrigir a apresentação

#### Scenario: Atualizar outros contextos
- **WHEN** cadastrar, editar cliente, mudar status, baixar ou corrigir com sucesso
- **THEN** futuras consultas às coleções, detalhe, painel e mês SHALL refletir o estado persistido pertinente
- **AND** consultas antigas em voo SHALL não substituir o resultado confirmado

### Requirement: Conferência de resultado incerto por aba

Após comando enviado com resposta perdida/não confiável ou confirmação indeterminada,
a interface SHALL preservar rascunho em memória, informar incerteza e bloquear os cinco
comandos em toda a aba. SHALL não anunciar sucesso/rollback, inferir cadastro por
semelhança ou repetir automaticamente. Consultas e navegação SHALL continuar disponíveis.

#### Scenario: Perder resposta antes ou depois do commit
- **WHEN** transporte perder resposta de cadastro/baixa, quer tenha havido commit ou não
- **THEN** SHALL assumir resultado incerto e bloquear novas confirmações ao navegar entre telas
- **AND** SHALL preservar rascunho/alvo em memória sem afirmar que houve rollback ou deduplicação

#### Scenario: Consultar e reconhecer sem reenviar
- **WHEN** pessoa acionar conferência, consultar dados com sucesso e reconhecer explicitamente que os conferiu
- **THEN** SHALL liberar novas confirmações sem reenviar nem declarar o comando anterior confirmado
- **AND** falha na consulta SHALL manter bloqueio e reconhecimento indisponível

#### Scenario: Reabrir após resultado incerto
- **WHEN** recarregar ou reabrir a aplicação após resposta perdida
- **THEN** SHALL consultar dados persistidos sem recuperar ou enviar comando pendente
- **AND** orientação SHALL exigir conferência antes de repetir operações sem resposta, sem prometer lembrar bloqueio descartado ou identificar cadastro automaticamente

### Requirement: Falhas e rascunhos acessíveis

A interface SHALL apresentar mensagens seguras pt-BR, associar erros conhecidos aos
campos e preservar rascunhos diante de recusa ou incerteza. SHALL distinguir 401 de
login humano e erro desconhecido de validação. Loading/erro/conferência SHALL ser
anunciáveis e operáveis por teclado nos dois temas, sem depender apenas de cor.

#### Scenario: Corrigir campo e manter foco
- **WHEN** API recusar campo conhecido ou retornar campo não mapeado
- **THEN** SHALL respectivamente associar erro ao campo pertinente e orientar foco, ou apresentar resumo seguro
- **AND** SHALL manter valores para correção sem inventar mensagem técnica ou perder erro silenciosamente

#### Scenario: Operar loading e recuperação em temas e viewports
- **WHEN** percorrer estados assíncronos, modais e conferência nos dois temas em 1366×768, 390×844 e zoom nativo 200% quando disponível
- **THEN** SHALL manter rótulos, foco perceptível, anúncios e ações alcançáveis, com rolagem localizada quando necessária
- **AND** SHALL preservar densidade no estado pronto, contraste vigente e exportação indisponível

### Requirement: Avaliação ponta a ponta pela API local

A avaliação SHALL usar SQLite isolado como fonte persistente e backend para regras,
consultas e escritas. Frontend SHALL apresentar dados e enviar comandos pela API
local, sem carteira real embutida em código, assets ou bundle. Falha da API SHALL
não ativar fonte fixa nem confirmar simulação somente no browser.

#### Scenario: Consultar e modificar contrato importado
- **WHEN** abrir contrato do lote aprovado e confirmar edição ou pagamento válido na avaliação
- **THEN** SHALL consultar e enviar o comando pela API, que valida e persiste a alteração no SQLite isolado
- **AND** frontend SHALL anunciar sucesso somente com confirmação do backend, preservando o protocolo de resultado incerto se a resposta se perder

#### Scenario: API indisponível na avaliação
- **WHEN** falhar uma consulta ou o envio de um comando à API local
- **THEN** SHALL apresentar falha ou resultado incerto conforme o estágio, sem substituir dados por seed ou simulação financeira em memória
- **AND** SHALL não anunciar escrita concluída sem confirmação persistida confiável

#### Scenario: Verificar distribuição da interface
- **WHEN** inspecionar fontes, assets e build frontend da avaliação
- **THEN** SHALL não conter a carteira real, planilha preenchida ou seed derivado de clientes reais
- **AND** dados aprovados SHALL chegar à interface somente pelas respostas da API local, sem confundir essa ausência no bundle com invisibilidade dos dados exibidos no navegador

### Requirement: Sessão privada de avaliação identificada

A execução de avaliação SHALL exigir banco local explícito e identificar na UI que
edições/pagamentos são simulações descartáveis, com aviso de seleção parcial quando
aplicável. SHALL não usar banco padrão implicitamente, publicar dados reais ou
alterar autenticação, loopback e proteção de origem existentes.

#### Scenario: Abrir seleção aprovada em banco isolado
- **WHEN** iniciar explicitamente avaliação com banco preparado e lote de seleção correspondente
- **THEN** SHALL mostrar identidade sanitizada/escopo do lote e aviso persistente de simulação nas telas locais
- **AND** SHALL não enviar caminho do banco, manifesto privado ou segredo ao browser

#### Scenario: Omitir destino da avaliação
- **WHEN** solicitar sessão de avaliação sem caminho explícito ou com lote/metadados incompatíveis
- **THEN** SHALL recusar antes de disponibilizar comandos comerciais de avaliação
- **AND** SHALL não abrir o banco padrão nem esconder falha usando dados demonstrativos

#### Scenario: Preservar modos já existentes
- **WHEN** iniciar demonstração pública ou modo local comum sem avaliação
- **THEN** SHALL manter os contratos existentes sem importar dados reais para a demonstração ou rotular operação comum como simulação

### Requirement: Simulações e referência sem alteração da carteira

A avaliação SHALL usar o dia de abertura como referência fixa da sessão e preservar
datas históricas comprovadas. Simulações SHALL persistir apenas no banco selecionado.
Complementar/recomeçar avaliação SHALL usar outro banco vazio; abrir/recarregar SHALL
não apagar, restaurar ou repetir pagamentos automaticamente.

#### Scenario: Simular e reiniciar
- **WHEN** editar ou pagar contrato durante avaliação e reiniciar no mesmo banco
- **THEN** SHALL conservar a alteração nessa base e renovar a referência na nova abertura
- **AND** SHALL continuar identificando simulação, sem alterar a planilha original ou banco operacional

#### Scenario: Recarregar não descarta simulações
- **WHEN** recarregar a interface ou encerrar/reabrir a stack depois de escrita confirmada
- **THEN** SHALL recuperar pela API os dados persistidos no mesmo SQLite, com IDs e valores conservados e revisão refletindo somente as escritas confirmadas
- **AND** a designação descartável SHALL não autorizar reset, seed ou restauração automática dessa base

#### Scenario: Conferir atrasos sem deslocar o passado
- **WHEN** abrir avaliação em dia posterior à referência de conferência do lote
- **THEN** SHALL calcular situação com os vencimentos originais e o dia de abertura
- **AND** SHALL manter histórico sem data fora dos recebimentos mensais, sem copiar cor histórica como atraso atual

#### Scenario: Renovar seleção sem apagar a anterior
- **WHEN** preparar outro banco com seleção complementada
- **THEN** SHALL iniciar a nova avaliação somente por escolha explícita desse destino
- **AND** SHALL não migrar pagamentos simulados, substituir a base anterior ou alegar que as alterações foram reais
