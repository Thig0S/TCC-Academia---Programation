# Spec Delta

## MODIFIED Requirements

### Requirement: Modo local explícito e isolado

A aplicação SHALL oferecer modo local persistido por configuração separada do
demonstrativo padrão. Falha da API SHALL não ativar demonstração, apagar SQLite ou
inserir seed. Modo local SHALL identificar base local, referência e necessidade de
autorização/homologação próprias para dados reais, sem afirmar que toda base é
sintética ou operacionalmente aprovada. SHALL não exigir login humano; demo/testes
SHALL permanecer sintéticos e independentes da base importada. A composição desktop
SHALL ser explícita e distinta da web local, restrita à base sintética própria do
piloto e sem alterar a composição demonstrativa padrão.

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

#### Scenario: Selecionar composição desktop
- **WHEN** abrir o build empacotado do piloto
- **THEN** SHALL usar ponte nativa e base exclusiva identificada como piloto sintético persistente
- **AND** SHALL não usar a configuração de demonstração, o proxy de desenvolvimento ou base de avaliação com carteira real

### Requirement: Conexão intermediada sem credencial no browser

O modo web local de desenvolvimento SHALL usar proxy somente em loopback, com segredo
técnico fornecido por ambiente ao processo servidor e destino fixo da API local.
Credencial SHALL não ser publicada em bundle, browser, URL, resposta, storage ou logs.
CORS da API SHALL permanecer desabilitado; a ponte SHALL não aceitar destino arbitrário.
O desktop SHALL usar ponte nativa restrita em vez desse proxy, com credencial somente
no lado nativo/backend e acesso limitado à webview local autorizada.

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

#### Scenario: Encaminhar pelo desktop sem relaxar o proxy web
- **WHEN** a interface desktop autorizada enviar operação admitida pela ponte nativa
- **THEN** SHALL encaminhar somente à API própria em loopback, sem expor credencial ao JavaScript
- **AND** o proxy web SHALL continuar exigindo Host/Origin/Fetch Metadata conforme seu requisito de proveniência

## ADDED Requirements

### Requirement: Ponte desktop limitada por operação

A ponte desktop SHALL admitir somente operações comerciais e de sessão explicitamente
permitidas, vindas da webview local autorizada. SHALL recusar destino, URL, método,
header, arquivo ou comando arbitrário antes de I/O. SHALL preservar status/corpo
contratuais sem seguir redirecionamentos, usar proxy de sistema ou publicar credencial.

#### Scenario: Operação legítima
- **WHEN** a webview autorizada consultar vendas ou confirmar comando permitido com parâmetros válidos
- **THEN** SHALL alcançar somente a rota/método local correspondente e devolver status e corpo sem transformação financeira
- **AND** SHALL preservar revisão textual, IDs opacos, centavos, datas e nulabilidade contratual

#### Scenario: Tentativa de ampliar a ponte
- **WHEN** houver operação desconhecida, URL externa, caminho/método/header arbitrário ou chamador não autorizado
- **THEN** SHALL recusar antes de encaminhar e sem fornecer segredo ou acesso genérico ao sistema

#### Scenario: Redirecionamento ou falha de transporte
- **WHEN** a chamada receber redirect ou perder resposta após encaminhamento de comando
- **THEN** SHALL não seguir o redirect nem reenviar a escrita
- **AND** a interface SHALL aplicar o protocolo existente de resultado incerto sem anunciar rollback

### Requirement: Semântica de confirmação preservada no desktop

O desktop SHALL conservar referência fixa, revisão observada, envio único e conferência
explícita após resposta perdida ou inválida. Navegação/recarga SHALL não repetir comandos;
falha de atualização depois de sucesso SHALL não desfazer a confirmação. Dados financeiros
SHALL continuar vindo do backend, sem reconstrução no transporte nativo.

#### Scenario: Precisão e concorrência pela ponte
- **WHEN** transportar revisão `9007199254740993`, ID reservado, datas civis de borda ou receber conflito de revisão
- **THEN** SHALL preservar os valores exatos e o conflito, sem converter revisão em número ou renovar silenciosamente a revisão do comando

#### Scenario: Resposta de pagamento perdida após commit
- **WHEN** um pagamento sintético confirmar no SQLite e sua resposta se perder antes da interface
- **THEN** SHALL bloquear novas confirmações e exigir consulta/reconhecimento humano conforme o protocolo existente
- **AND** SHALL não executar segundo pagamento nem deduzir rollback pela falha de transporte

#### Scenario: Refresh de leitura falha após sucesso
- **WHEN** escrita tiver resposta confirmada e uma leitura subsequente falhar
- **THEN** SHALL distinguir confirmação comercial da falha de atualização sem reenviar a escrita

### Requirement: Estados nativos acessíveis e navegação empacotada

O desktop SHALL preservar rotas internas, reload, temas, formulários e conferência
acessíveis, acrescentando estados de inicialização, falha e saída em pt-BR, com foco
visível e anúncio pertinente. SHALL manter conteúdo alcançável nos viewports previstos
e zoom nativo 200%, sem depender apenas de cor.

#### Scenario: Navegar e recarregar detalhe instalado
- **WHEN** abrir um detalhe, navegar por links internos e recarregar no executável instalado
- **THEN** SHALL manter navegação válida e consultar a mesma identidade persistida sem seed nem erro de caminho de asset

#### Scenario: Percorrer erro e saída por teclado
- **WHEN** operar inicialização, erro, formulários, conferência e confirmação de saída nos dois temas e zoom ampliado
- **THEN** SHALL manter textos, ações e foco acessíveis, permitindo rolagem quando necessária

### Requirement: Skeleton da consulta inicial de Visão Geral

Enquanto a primeira consulta da Visão Geral estiver pendente, a composição desktop
SHALL apresentar um skeleton com a estrutura da página: metadados de referência/mês,
quatro indicadores financeiros e três resumos. Os placeholders SHALL ser decorativos,
sem valores, registros ou mensagens de vazio inventados; o estado SHALL anunciar
carregamento acessível e não animar quando movimento reduzido estiver ativo.

#### Scenario: Carregamento inicial pendente
- **WHEN** a aplicação abrir e a consulta de Visão Geral ainda não tiver respondido
- **THEN** SHALL mostrar os quatro cartões de indicadores e os três painéis com placeholders
- **AND** SHALL anunciar carregamento sem expor valores ou declarar coleções vazias

#### Scenario: Consulta inicial resolve
- **WHEN** a consulta retornar dados ou falha
- **THEN** SHALL remover o skeleton e exibir dados reais, vazio após sucesso vazio, ou estado de erro
- **AND** SHALL não manter skeleton sob conteúdo concluído nem converter erro em vazio

### Requirement: Atalho lateral para cadastrar venda

A navegação principal SHALL apresentar o link “Cadastrar Venda” entre “Visão Geral” e
“Vendas”, com símbolo de adição relacionado a cadastro, texto nomeado e estado da rota
atual acessível. O link SHALL navegar à rota existente `/vendas/nova` em demo/local/
desktop sem alterar o formulário ou contratos de venda.

#### Scenario: Abrir formulário pelo atalho lateral
- **WHEN** selecionar “Cadastrar Venda” na navegação principal
- **THEN** SHALL navegar para `/vendas/nova` e renderizar o formulário de nova venda
- **AND** SHALL indicar a rota como página atual sem duplicar a rota ou criar outro formulário
