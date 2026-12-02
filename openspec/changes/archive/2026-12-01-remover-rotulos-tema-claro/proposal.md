# Proposal

## Why

A interface voltada à validação ainda exibe rótulos de demonstração/avaliação, avisos sobre o ambiente e uma exportação assumidamente indisponível, além de ocupar espaço com um cabeçalho global. Esses elementos não são necessários aos validadores; o tema claro deve ser a experiência inicial e sua alternância deve estar em Configurações.

## What Changes

- Remover textos de protótipo, demonstração, demo, avaliação, simulação e avisos ambientais visíveis, sem alterar mensagens funcionais de erro, validação e confirmação incerta.
- Remover o cabeçalho global, mantendo navegação, atalho de conteúdo e H1 de cada página; retirar a assinatura demonstrativa dos cabeçalhos de página.
- Mover o controle acessível de tema para Configurações e iniciar no tema claro, inclusive após recarga.
- Remover a seção ilustrativa de exportação de Relatórios.
- Preservar modos internos, fontes de dados, regras financeiras, API e persistência.

## Capabilities

### New Capabilities

### Modified Capabilities

- `navegacao-aplicacao`: remover avisos/rótulos ambientais, cabeçalho global e exportação ilustrativa; manter as rotas e a navegação acessível.
- `temas-visuais`: tema claro inicial e controle em Configurações.

## Impact

PRD FON-052/RF-057–059/CA-096–098; TDD DEC-047. Afeta shell Angular, Configurações, serviço de tema, cabeçalhos de página, avisos de avaliação, página não encontrada, Relatórios e testes relacionados. Sem alterações em API, dependências, dados ou domínio.
