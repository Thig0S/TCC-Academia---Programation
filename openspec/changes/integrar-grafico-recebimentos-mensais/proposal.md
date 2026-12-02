# Proposal

## Why

A seção expansível “Recebimentos no mês” mostra o total e a tabela de movimentos, mas não apresenta uma visualização gráfica junto deles. O gráfico diário equivalente já existe em Relatórios, porém isolado em outro bloco; reuni-lo à seção torna a leitura da distribuição mensal mais contextual sem criar novos dados ou cálculos.

## What Changes

- Reposicionar o gráfico de barras diárias existente para dentro da seção expansível “Recebimentos no mês”, junto do total e da tabela de movimentos.
- Manter apenas uma ocorrência visual do gráfico diário, reutilizando série, escala e tabela diária equivalente existentes.
- Preservar período, critérios financeiros, estados vazios e acesso acessível à tabela.

## Capabilities

### New Capabilities

### Modified Capabilities
- `relatorios-financeiros`: especificar a localização contextual do gráfico diário na seção expansível e sua apresentação junto ao total/tabela.

## Impact

- PRD: FON-053, RF-060 e CA-099; TDD: DEC-048.
- Angular: template e testes da página Relatórios; não se prevê mudança em cálculos, API, dados, dependências ou regras financeiras.
- OpenSpec: delta de `relatorios-financeiros`.
