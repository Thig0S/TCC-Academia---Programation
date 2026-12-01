# Design

## Context

Ver `proposal.md` para motivação e PRD/RF-018–020/CA-042/043, seção “Refinamento de Relatórios”, para escopo. O desenho central está na extensão DEC-032 de `docs/tdd/tdd.md` (01/12/2026). Este design é necessário pela composição de séries monetárias, geometria e acessibilidade antes de codificar.

Observado na main `470cb85`: `Relatorios` já deriva estado por `computed`, consulta via `FONTE_VENDAS` e rejeita respostas de chave antiga. Seu template contém SVG diário `760×300`, tabela diária, seção histórica sem data e cinco `details`. `RelatorioMensalLeitura` fornece todas as coleções/totais requeridos. Não há necessidade de backend ou DTO novo. Testes de componente e E2E ainda exigem tabela diária/seção sem data e devem ser adaptados sem perder asserções financeiras.

A spec principal ainda contém a redação anterior ao dashboard integrado (#32), enquanto `openspec/changes/dashboard-relatorios/` documenta a implementação vigente. O delta desta Change explicita a nova apresentação e conserva o comportamento mensal existente; não executa sync/archive da Change anterior. Desktop não está neste worktree e não deve ser incorporado para realizar o refinamento.

## Goals / Non-Goals

**Goals:**
- Derivar apresentação somente de `RelatorioMensalLeitura` pronto, preservando identidade, centavos e estados de consulta.
- Encapsular geometria/paletas/legenda das pizzas sem acoplar componentes à fonte de dados.
- Compactar o diário com equivalente textual consultável, sem recriar lista diária oculta ou extensa.
- Compartilhar o componente entre demo e local; manter escolhas compatíveis com futura reconciliação desktop.

**Non-Goals:**
- Alterar regras de seleção/elegibilidade, contratos da API, fonte de dados, persistência, endpoints ou dependências.
- Criar biblioteca genérica de dashboard, novos filtros ou chamadas por contrato.
- Alterar shell/rotas, concluir desktop, mudar workflow ou implantar durante o planejamento.

## Decisions

### D1 — Projeções puras locais em centavos

Propor `relatorios.graficos.ts` com testes próprios dentro da funcionalidade. Entrada é o DTO existente; saída são quatro séries com ID, nome, centavos e proporção visual. Derivar em `computed` somente quando `dados()` está pronto para a chave atual. Não reutilizar o cálculo de domínio `calcularRelatorio`, cuja entrada não é o DTO da tela, nem criar projeções financeiras paralelas aos totais recebidos.

| Série | Campo e agrupamento | Reconciliação |
| --- | --- | --- |
| Vendas do mês | `vendasDoMes[].valorTotalEfetivoCentavos` por venda | `totalVendasMesCentavos` |
| Parcelas em aberto | `saldos[].saldoCentavos` por `venda.id` | `totalEmAbertoCentavos` |
| Parcelas vencidas | `parcelasAtrasadas[].parcela.valorBaseCentavos` somado por `venda.id` | `totalAtrasadoCentavos` |
| Prejuízo | `parcelasPrejuizo` somente `incluirNoTotal`, valor-base por venda | `totalPrejuizoCentavos` |

Utilizar soma segura de centavos existente; números fracionários só em geometria/percentual. Não contar parcela duas vezes nem fundir clientes homônimos. Ordenar valor decrescente/ID em empate sem alterar a ordem das tabelas. Se divergirem as somas do DTO, mostrar indisponibilidade gráfica mantendo dados de origem. Valor zero não gera fatia; total zero é vazio. Arco único de 360° requer círculo explícito; testar valores desiguais, percentuais arredondados e coordenadas finitas.

Alternativa rejeitada: calcular uma pizza única somando os quatro universos, pois atraso sobrepõe aberto e Prejuízo é separado.

### D2 — Componente apresentacional SVG de pizza

Propor `grafico-pizza` local à pasta `relatorios/`, com template/estilo/testes proporcionais. Inputs são série, título, total e identidade de paleta; sem injeção de `FONTE_VENDAS`. SVG usa bindings `attr.*`, título/descrição únicos por card e paths/círculo com classes/tokens, sem estilos inline dinâmicos. Legenda HTML mostra índice, nome com identificação do contrato, BRL, percentual e link por ID completo. Sem top-N ou “Outros”; legendas longas ficam em região local rolável e operável por teclado. IDs iguais em múltiplos cards não colidem em IDs de acessibilidade.

Escolha sem dependência: a aplicação já usa SVG diário. Biblioteca externa/canvas agregaria tamanho, manutenção e alternativa acessível extra. Documentação Angular consultada via Context7 para `computed` e atributos SVG; versão indexada 22.2.6 indisponível, portanto build/testes com versão fixada devem confirmar compatibilidade. Não atualizar Angular/Tailwind.

### D3 — Cards, cores e agrupamento

Proposta de apresentação:

```text
Relatorios / seletor mensal / exportacao indisponivel
Movimentacao do mes: totais recebido e vendido
+-------------------------+-------------------------+
| Recebimentos por dia     | Vendas do mes (pizza)   |
| barras + consulta do dia | legenda + detalhes      |
+-------------------------+-------------------------+
Recebimentos no mes (detalhes recolhidos)
Posicao atual / referencia / totais
+-------------------------+-------------------------+
| Em aberto (pizza)       | Vencidas (pizza)        |
| legenda + detalhes      | legenda + detalhes      |
+-------------------------+-------------------------+
| Prejuizo (pizza)                                  |
| legenda elegivel + detalhes de todas as pendencias |
+---------------------------------------------------+
```

Em móvel, uma coluna; diagramas não impõem largura fixa. Manter cinco indicadores e cinco `details` independentes com título/total visíveis, mesmo que associados aos cards. Paletas propostas: azul, verde/teal, âmbar e vermelho/violeta; verificar cada tema e separação entre setores. Índices/rótulos/valores fornecem significado sem cor. Não reduzir tipografia das tabelas existentes para compactar. Legendas e tabelas podem rolar localmente, nunca o documento horizontalmente.

### D4 — Diário compacto e remoções estritamente visuais

Redimensionar a área do gráfico diário para até 280 CSS px a 100%, ajustando viewBox/margens e preservando leitura de eixos/dias. Remover a tabela diária do template. Adicionar seletor nativo “Dia dos recebimentos” com todos os dias civis da série e saída textual nomeada data/valor (anúncio discreto da alteração). Seletor opera por teclado e inicia no primeiro dia; novo mês reseta seleção sem foco inesperado; mês inválido não troca resultado.

Retirar toda a seção histórica sem data e o seu total do template. Não alterar `recebimentosSemData`, `totalRecebidoSemDataCentavos`, fonte/DTO ou backend. Dados continuam nos detalhes de venda e nos cálculos. Preservar a tabela mensal Recebimentos e as quatro tabelas de contratos, inclusive pendências de Prejuízo não elegíveis; a pizza explica seu recorte.

Alternativas rejeitadas: deixar a tabela diária apenas fora da tela (contraria simplificação); eliminar consulta dos valores diários (perde acessibilidade); substituir tabelas pelas pizzas (rejeitado no Harness).

### D5 — Verificação preserva contratos e fluxos

Atualizar `relatorios.spec.ts` e E2E que hoje usam “Tabela diária equivalente de recebimentos”/“Tabela de recebimentos sem data”. Substituir somente expectativas de apresentação removida por ausência + consulta compacta + preservação financeira; não eliminar fixtures sem data, nomes iguais, mais de cinco registros ou cenários de correção/status. Escopar seletores SVG ao gráfico específico, pois agora há cinco gráficos. Revisar `frontend/e2e/formularios-vendas.spec.ts`, `demonstracao-inicial.spec.ts`, `relatorios-cobranca.spec.ts`, testes locais e fixture de paginação conforme impacto real.

Testar zero/uma/muitas fatias, identidade por ID opaco, soma exata, exclusões de Prejuízo, datas extremas e perda/atraso de resposta sem exibir dados antigos como atuais. Capturas sintéticas antes/depois, contraste e teclado em dois temas/duas larguras; medir o card diário. Zoom nativo 200% não se substitui por CSS zoom ou viewport. Limitação, se houver, deve ser explícita e critério pendente não deve ser marcado executado.

## Risks / Trade-offs

- Muitas fatias e cores repetidas → IDs/rótulos/índices e legenda completa em rolagem local; nenhuma truncagem de valores ou agregação silenciosa.
- Remoção visual interpretada como remoção contábil → testes preservam recebimentos sem data no pago/saldo/elegibilidade e ausência no mensal/série.
- Percentuais arredondados não somam exatamente 100% → informar arredondamento quando necessário; total exato é sempre em centavos, não recalculado de percentuais.
- Geometria enganosa diante de DTO inconsistente → mensagem de indisponibilidade e detalhes originais, sem corrigir valores silenciosamente.
- Cards compactos sacrificarem legibilidade → layout responsivo com texto preservado e região diária limitada, sem comprimir fontes.
- Desktop futuro divergir → manter sem estilos inline dinâmicos/dependências novas; verificar composição/CSP nativa quando a branch desktop for reconciliada, sem alegar validação nativa aqui.

## Migration Plan

Sem migração de dados, API ou lockfile. Roadmap RRP-01–05 no TDD: projeções/testes → componente/cards → diário/remoções → regressões e evidências → fechamento rastreável/archive/PR único. Cada funcionalidade deve ter commit com testes/documentação; todas ficam na mesma branch/PR após conclusão integral. Não criar PR de planejamento antecipado.

Na futura implementação: build demo com base path `/TCC-Academia---Programation/`, build local, testes e inspeção de assets sem dependência backend no bundle demonstrativo. Workflow existente permanece igual. Deploy real só após merge autorizado; rollback de apresentação, se necessário, é novo commit/PR, sem restauração de banco. Nenhuma execução de aplicação ou deploy nesta etapa de proposta.
