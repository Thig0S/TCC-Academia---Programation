# Spec Delta

## ADDED Requirements

### Requirement: Barra de rolagem coerente com o tema

A aplicação SHALL estilizar as barras de rolagem verticais da página e de regiões internas com cores compatíveis com o tema ativo. A apresentação SHALL preservar a rolagem nativa, dimensões, acesso ao conteúdo e cores do sistema em modo de alto contraste.

#### Scenario: Usar a rolagem nos temas claro e escuro
- **WHEN** a pessoa percorrer a página ou uma região interna nos temas claro e escuro
- **THEN** o indicador e o trilho SHALL apresentar cores adequadas e distintas entre os temas, e o hover SHALL ser perceptível quando suportado
- **AND** a rolagem por teclado e toque SHALL continuar disponível sem mudança de dimensões ou conteúdo alcançável

#### Scenario: Alternar tema durante a rolagem
- **WHEN** a pessoa alternar entre claro e escuro sem recarregar a página
- **THEN** a aparência da barra SHALL acompanhar o tema ativo sem alterar a posição nem o funcionamento da rolagem

#### Scenario: Preservar modo de alto contraste
- **WHEN** o sistema operacional ou navegador usar modo de cores forçadas
- **THEN** a aplicação SHALL deixar o navegador apresentar as barras com as cores nativas do sistema
