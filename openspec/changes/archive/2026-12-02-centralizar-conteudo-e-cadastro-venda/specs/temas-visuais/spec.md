## ADDED Requirements

### Requirement: Bloco de conteúdo centralizado nas páginas selecionadas

Visão Geral, Vendas Em aberto, Quitadas e Prejuízo SHALL apresentar o bloco principal centralizado horizontalmente no espaço de conteúdo, com largura máxima responsiva e ocupação da largura útil em telas menores. Textos, controles e tabelas SHALL manter alinhamento interno adequado à leitura. A página Inativas SHALL manter o comportamento visual existente.

#### Scenario: Centralizar o bloco em viewport largo
- **WHEN** a pessoa consultar qualquer uma das quatro páginas selecionadas em viewport de 1920×1080
- **THEN** o bloco SHALL estar centralizado em relação à área principal, excluindo a barra lateral, e respeitar o limite de largura definido pela implementação
- **AND** textos e tabelas SHALL continuar alinhados para leitura, sem centralização de células ou parágrafos

#### Scenario: Usar o espaço disponível em viewport menor
- **WHEN** a pessoa consultar as páginas selecionadas em 1366×768 ou 390×844
- **THEN** o bloco SHALL ocupar a largura disponível até seu limite máximo, respeitando o espaçamento lateral existente
- **AND** SHALL não introduzir rolagem horizontal; no viewport estreito, conteúdo e controles SHALL continuar utilizáveis

#### Scenario: Preservar Inativas e temas
- **WHEN** a pessoa consultar Inativas ou alternar entre os temas claro e escuro
- **THEN** Inativas SHALL preservar o layout existente e as quatro páginas SHALL manter contraste, estilos e estados visuais dos dois temas
