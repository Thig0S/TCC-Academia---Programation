# Proposal

## Why

As listagens omitem CPF/telefone e repetem o acesso ao detalhe em Visualizar,
embora o nome já seja um link. O pedido visa facilitar a identificação da venda
nas quatro coleções e concentrar a edição na página de detalhes existente.

## What Changes

- Exibir em Vendas, Quitadas, Inativas e Prejuízo exatamente: Cliente, CPF,
  Telefone, Valor Total, Parcelas, Saldo, Próximo vencimento e Situação.
- Retirar Data da venda e Ações da tabela; preservar data no detalhe, busca e
  ordenação existentes.
- Formatar CPF/telefone com utilitários atuais e mostrar “Não informado no legado”
  quando ausentes, sem inventar dados.
- **BREAKING (interface):** remover os links Visualizar/Editar das linhas, sem menu
  substituto. O nome continua abrindo o detalhe do mesmo ID e Editar permanece no
  detalhe; URL direta de edição permanece válida.
- Renomear cabeçalhos sem mudar contagem pagas/total, saldo devedor ou total-base
  atualmente mostrado. Preservar regras, filtros, paginação e acessibilidade.
- Atualizar testes e documentação que exigem ações/colunas antigas.

Fora do escopo: regras financeiras, novos campos/formulários, API/banco,
importação, relatórios/Visão Geral, empacotamento e pendências da Change desktop.
A implementação foi autorizada pelo pedido explícito de apply e está concluída;
inspeção manual de zoom nativo 200% foi informada pelo usuário e não reproduzida
independentemente pelo agente.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `consulta-vendas`: revisar conteúdo das quatro listagens, acesso ao detalhe e
  à edição e contratos visuais/acessíveis que ainda exigem as ações antigas.

## Impact

Tabela Angular compartilhada em
`frontend/src/app/funcionalidades/vendas/componentes/tabela-vendas/`, bindings das
páginas consumidoras se obsoletos, testes de listas/detalhe/edição e E2E em
`frontend/e2e/`. Reutiliza contatos do resumo, formatadores e Editar no detalhe;
sem dependências, endpoints ou migrations novos.

Rastreabilidade: `docs/prd/vendas-em-aberto.md`, FON-056/057, RF-064–067,
CA-104–108 → `docs/tdd/tdd.md`, DEC-050/LIST-01–03 → esta Change.
Os requisitos vigentes de `consulta-vendas` que exigem Visualizar, Editar na linha
e colunas antigas serão substituídos explicitamente por delta, não ignorados.
Base: main `470cb85`; branch dedicada `feature/alteracao-listagem-vendas`.
Change implementada e verificações registradas em `tasks.md`; sincronização/archive
e PR são etapas finais de entrega, sem autorização para merge.
