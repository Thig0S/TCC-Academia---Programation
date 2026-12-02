# Design

## Context

Ver proposal.md e `specs/relatorios-financeiros/spec.md`. `Relatorios` já possui um gráfico SVG de barras e cálculos de posição/escala baseados em `recebimentosDiarios`; o bloco atual também contém a tabela diária acessível. A seção expansível “Recebimentos no mês” contém o resumo de total e tabela dos movimentos. Ambas recebem o mesmo relatório mensal selecionado.

## Goals / Non-Goals

**Goals:**
- Manter uma única apresentação gráfica diária e vinculá-la estruturalmente à seção de recebimentos.
- Preservar tabela equivalente e informação sumária disponível com a seção recolhida.

**Non-Goals:**
- Alterar modelo, cálculo, fonte, datas de inclusão, totais, seleção do mês ou gráficos de outras seções.
- Criar gráficos adicionais ou expandir a distribuição para categorias, tendência ou comparação entre meses.

## Decisions

- Reposicionar o bloco existente do gráfico (cabeçalho, descrição, SVG, tratamento de zero e tabela diária equivalente) para o conteúdo da seção `<details>` de recebimentos. Isso reutiliza integralmente a série e evita duas apresentações concorrentes; alternativa rejeitada: duplicar o gráfico, que repetiria informação e criaria risco de divergência.
- Deixar total e título no `<summary>`, e conteúdo detalhado (gráfico, tabela diária e tabela de movimentos) dentro do `<details>`. Assim a visualização contextual acompanha a expansão sem transformar a seção em um painel sempre aberto.
- Manter `relatorio.recebimentosDiarios` como origem do SVG e tabela diária; os dados por movimento permanecem na tabela existente. Não somar de novo as alocações dos lotes nem criar projeção na camada Angular.
- Atualizar testes de `relatorios.spec.ts` para a estrutura/landmark únicos e validar total, série e tabela; adaptar E2E focados na abertura e responsividade. Não é necessário adicionar dependência de gráficos: a renderização SVG nativa atual é suficiente.

## Risks / Trade-offs

- [A seção inicialmente recolhida oculta o gráfico até ser aberta] → manter título e total no resumo e garantir operação por teclado através do elemento nativo `<summary>`.
- [Movimento do SVG pode quebrar seletores ou descrições duplicadas] → atualizar testes semânticos, IDs e relação `aria-labelledby`/`aria-describedby`, mantendo identificadores únicos.
- [A tabela de dias e a de recebimentos podem ocupar mais altura] → manter as regiões de rolagem horizontal local existentes e fluxo vertical natural da página.

## Migration Plan

Sem migração de dados ou API. A mudança é puramente de template e testes; rollback consiste em restaurar o bloco gráfico para a seção própria anterior, sem efeito nos dados.
