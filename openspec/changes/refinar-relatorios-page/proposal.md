# Proposal

## Why

A página de Relatórios exige muita rolagem por causa da tabela diária extensa e apresenta pouca síntese visual das vendas e posições financeiras. O solicitante quer quatro pizzas monetárias e um gráfico diário compacto, removendo a lista diária e a seção histórica sem data, sem alterar regras financeiras.

## What Changes

- Adicionar pizzas por valor de contrato em Vendas do mês, Parcelas em aberto, Parcelas vencidas e Prejuízo, com paletas distintas, legenda acessível e reconciliação dos respectivos totais.
- Compactar o gráfico diário em card; remover a tabela diária de 28–31 linhas e oferecer consulta compacta de data/valor por teclado.
- Remover a seção de recebimentos históricos sem data e seu total da página, preservando dados, contratos de leitura e efeitos no pago/saldo/elegibilidade.
- Manter os cinco detalhes expansíveis completos, incluindo Recebimentos no mês, com navegação por contrato; pizzas não substituem tabelas.
- Preservar seleção mensal, referência, estados de consulta, temas, precisão em centavos e isolamento demo/local. Aplicação compartilhada também destinada ao desktop quando sua branch for reconciliada.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `relatorios-financeiros`: apresentação compacta diária, composição monetária em quatro pizzas e retirada da seção histórica sem data, mantendo semântica financeira e consulta detalhada.

## Impact

- Rastreabilidade: PRD `docs/prd/vendas-em-aberto.md`, seção “Refinamento de Relatórios”, RF-018–020/CA-042/043; TDD `docs/tdd/tdd.md`, extensão DEC-032/roadmap RRP-01–05.
- Frontend: `frontend/src/app/funcionalidades/relatorios/relatorios.ts`, `.html`, `.spec.ts`, auxiliares/componente de gráficos locais propostos, testes E2E e `frontend/README.md` na implementação.
- Nenhuma mudança de backend, API, DTO, banco, dependência ou workflow identificada como necessária. O workflow existente publica somente frontend demonstrativo após integração autorizada na main; não publicar dados reais.
- Fora do escopo: merge/conclusão da Change desktop, gráficos adicionais, exportação real, novas regras financeiras, filtros ou persistência.
- A spec principal ainda proíbe seletor/gráficos apesar do dashboard integrado pelo PR #32; o delta dessa Change registra a apresentação vigente mais este refinamento, substituindo explicitamente a restrição antiga sem alterar as demais Changes. A obrigação antiga de seção sem data e a tabela diária do delta `dashboard-relatorios` serão substituídas apenas na apresentação.
- Planejamento somente: nenhum teste de aplicação, implementação, archive, PR ou deploy realizado nesta etapa.
