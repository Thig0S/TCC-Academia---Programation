## ADDED Requirements

### Requirement: Atalho lateral para cadastrar venda

A navegação principal SHALL apresentar o item “Cadastrar Venda” entre “Visão Geral” e “Vendas”, com ícone decorativo relacionado a cadastro e destino para a rota existente `/vendas/nova`. O item SHALL ter foco perceptível e indicação programática de página atual quando ativo, mantendo Vendas visualmente ativo como contexto. A ação “Nova venda” da página Vendas SHALL permanecer disponível.

#### Scenario: Acessar o cadastro pela barra lateral
- **WHEN** a pessoa acionar “Cadastrar Venda” por mouse ou teclado
- **THEN** SHALL acessar `/vendas/nova` e visualizar o formulário de cadastro existente
- **AND** o item SHALL ter foco perceptível e indicação programática de página atual quando ativo
- **AND** Vendas SHALL permanecer visualmente ativo como contexto, sem marcar o link Vendas como a página atual

#### Scenario: Preservar acesso ao cadastro pela listagem
- **WHEN** a pessoa estiver na página Vendas
- **THEN** a ação existente “Nova venda” SHALL continuar disponível e acessar o mesmo formulário

#### Scenario: Consultar o destino Quitadas
- **WHEN** a pessoa acessar Quitadas pela opção interna de Vendas
- **THEN** o título SHALL identificar Vendas quitadas e o módulo Vendas SHALL permanecer visualmente ativo
- **AND** Quitadas SHALL ser indicado como destino atual
