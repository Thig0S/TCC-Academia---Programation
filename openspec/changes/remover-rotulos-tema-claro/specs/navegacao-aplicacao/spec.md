# Spec Delta

## MODIFIED Requirements

### Requirement: Navegação principal e contexto de Vendas

A aplicação SHALL oferecer navegação com ícones decorativos e rótulos Visão Geral, Vendas, Relatórios e Configurações, indicando visualmente o módulo ativo. Quitadas e detalhes de venda SHALL pertencer a Vendas, sem quinto módulo, Clientes ou Parcelas independentes. O perfil Administrador SHALL ser identificado como estático, sem sugerir autenticação.

#### Scenario: Percorrer os módulos
- **WHEN** a pessoa acionar cada item da navegação principal
- **THEN** SHALL acessar o destino correspondente com seu título visível
- **AND** o destino atual SHALL ter indicação visual e programática de localização
- **AND** a identidade de navegação SHALL permanecer visível sem aviso demonstrativo

#### Scenario: Consultar o destino Quitadas
- **WHEN** a pessoa acessar Quitadas pela opção interna de Vendas
- **THEN** o título SHALL identificar Vendas quitadas e o módulo Vendas SHALL permanecer visualmente ativo
- **AND** Quitadas SHALL ser indicada como página atual, com retorno disponível para Vendas
- **AND** o perfil estático e o atalho de Configurações SHALL não oferecer login ou gestão de conta

#### Scenario: Orientar contexto e retorno no detalhe
- **WHEN** a pessoa abrir detalhes de uma venda aberta, quitada ou inexistente
- **THEN** Vendas SHALL permanecer como módulo visualmente ativo, sem marcar a lista como a página atual do detalhe
- **AND** SHALL haver título principal específico e links explícitos para Vendas e Quitadas, inclusive no acesso direto sem histórico anterior
- **AND** após navegação interna bem-sucedida o título principal SHALL receber foco conforme o contrato da estrutura

### Requirement: Conteúdo comercial honestamente indisponível

Visão Geral e Relatórios SHALL apresentar consultas financeiras reais da sessão conforme visao-geral e relatorios-financeiros, sem mensagens de conteúdo ainda indisponível. Vendas, Quitadas e detalhes SHALL manter consultas e ações funcionais de cadastro, edição e recebimento, conforme elegibilidade, sem exportação. Relatórios SHALL não oferecer exportação ilustrativa nem indisponível.

#### Scenario: Abrir cada página comercial inicial
- **WHEN** a pessoa acessar Visão Geral ou Relatórios
- **THEN** SHALL encontrar dados derivados da sessão, com referência e períodos identificados, distinguindo consulta vazia de funcionalidade indisponível
- **AND** SHALL não encontrar números financeiros fixos, vendas inventadas à parte da fonte ou ações de cadastrar, editar ou pagar nesses dois módulos
- **AND** exportação SHALL não ser apresentada em Relatórios

#### Scenario: Consultar páginas entregues sem promessa de mutação
- **WHEN** a pessoa acessar Vendas, Quitadas ou detalhes
- **THEN** SHALL encontrar as consultas reais previstas em consulta-vendas, não a mensagem de que nenhuma consulta foi realizada
- **AND** SHALL encontrar somente ações funcionais: Nova venda em Vendas, Editar nas duas listas e detalhe, e Receber no detalhe com pendências; nenhuma exportação nesses destinos
- **AND** Configurações e o controle de temas SHALL permanecer acessíveis, sem avisos de ambiente
- **AND** abrir um fluxo ou navegar SHALL não confirmar operações automaticamente

## ADDED Requirements

### Requirement: Configurações sem avisos ambientais

Configurações SHALL apresentar o título e o controle de tema acessível, sem avisos que classifiquem o produto ou a sessão como protótipo, demonstração, avaliação ou simulação, nem avisos sobre dados artificiais, persistência, recarga ou uso local. Os fatos técnicos dos modos SHALL permanecer inalterados internamente.

#### Scenario: Acessar Configurações em qualquer modo
- **WHEN** a pessoa acessar Configurações pela navegação em qualquer modo
- **THEN** SHALL encontrar o controle acessível para alternar tema
- **AND** SHALL não encontrar avisos de avaliação, demonstração, simulação ou limitações ambientais

#### Scenario: Recarregar o modo local
- **WHEN** a pessoa reabrir o modo local e consultar Configurações
- **THEN** a persistência de negócios, referência e comportamento de conferência SHALL permanecer tecnicamente inalterados
- **AND** Configurações SHALL não exibir aviso ambiental nem controle fictício de operações indisponíveis

## MODIFIED Requirements

### Requirement: Orientação por teclado e adaptação da estrutura

A estrutura SHALL permitir acessar todos os destinos, o controle de tema em Configurações e o conteúdo principal por teclado, com foco perceptível e sem aprisionamento. Após navegação interna bem-sucedida para outra página, o foco SHALL orientar para seu título principal. Navegação, título e conteúdo SHALL permanecer legíveis sem corte horizontal nos viewports técnicos de 1366 × 768 e 390 × 844.

#### Scenario: Navegar sem mouse
- **WHEN** a pessoa percorrer e acionar os links usando teclado
- **THEN** SHALL perceber o foco e alcançar cada destino e o controle de tema em Configurações
- **AND** após mudar de página internamente o título principal de destino SHALL receber foco
- **AND** um atalho para o conteúdo SHALL permitir ultrapassar a navegação repetitiva

#### Scenario: Ler a estrutura em viewport pequeno
- **WHEN** a pessoa abrir cada destino em 390 × 844 e depois em 1366 × 768
- **THEN** navegação, título e controles SHALL permanecer alcançáveis e legíveis sem rolagem horizontal da página
- **AND** a adaptação SHALL não ocultar destinos nem depender de ações exclusivas de mouse
