# Tasks

Planejamento somente, baseado em PRD/RF-018–020/CA-042/043 e TDD/DEC-032 extensão de 01/12/2026, roadmap RRP-01–05, `proposal.md`, `design.md` e delta `relatorios-financeiros`. Nenhuma tarefa de implementação está autorizada ou concluída nesta proposta. Iniciar somente após revisão e novo pedido explícito de apply. Manter commits por funcionalidade com testes/documentação correspondentes na branch `feature/refinamento-relatorios`.

## 1. RRP-01 — Baseline e projeções monetárias

- [x] 1.1 Após autorização de apply, capturar a página atual com sintéticos em 1366×768/390×844 e claro/escuro; registrar arquivos existentes e ambiente em `frontend/README.md`, incluindo lista diária/histórico e dimensões do gráfico como baseline (CA-043).
- [x] 1.2 Criar projeções puras em `relatorios.graficos.ts` a partir do DTO existente para vendas efetivas, saldos, vencidas por venda e Prejuízo elegível; verificar soma exata por seção, identidade por ID, homônimos, múltiplas parcelas, ordem determinística, não mutação e divergência com total em testes próprios; documentar contrato e resultados no mesmo commit (D1; CA-042).
- [x] 1.3 Implementar geometria/percentuais de pizza sem novo pacote; testar zero, uma fatia de 100%, muitas fatias, valores desiguais, ausência de NaN/infinito e arredondamento sem alterar centavos; documentar os limites visuais e resultado dos testes (D1/D2; CA-042/043).

## 2. RRP-02 — Pizzas e detalhes acessíveis

- [x] 2.1 Criar componente apresentacional `grafico-pizza` local à funcionalidade com SVG, título/descrição únicos, legenda HTML completa, BRL/percentuais/identificação por contrato e links por ID; testar renderização, vazio, divergência, mais de cinco fatias, nomes iguais, IDs opacos e rolagem/teclado da legenda; registrar decisões e testes no README (D2; CA-042/043).
- [x] 2.2 Integrar quatro pizzas/cards ao `Relatorios` com dados derivados somente da consulta pronta, paletas distintas e layout mensal/posição atual; testar os quatro totais, elegibilidade de Prejuízo, estados carregando/erro/chave obsoleta e ausência de consultas por fatia ou comandos comerciais; documentar comportamento e verificações no commit (D1–D3; CA-042).
- [x] 2.3 Associar os cards às quatro tabelas existentes sem remover o quinto detalhe de Recebimentos no mês; verificar em componentes e navegador que cinco expansões iniciam fechadas, abrem independentemente por teclado e preservam foco/abertura na troca mensal, tabelas completas/contatos/ordem/links e linhas Prejuízo fora do total; registrar evidências sintéticas no README (D3; CA-043).

## 3. RRP-03 — Diário compacto e remoções visuais

- [x] 3.1 Compactar o gráfico diário em card e substituir a tabela diária extensa por seletor de dia e saída textual data/BRL acessível; testar todos os dias/zeros, fevereiro bissexto, virada de mês, calendário extremo, reset no novo mês sem deslocar foco e seleção inválida preservada; medir área gráfica ≤280 CSS px a 100%, manter eixos legíveis e documentar resultado (D4; CA-042/043).
- [x] 3.2 Remover a seção histórica sem data e seu total somente do template, preservando DTO/fontes/backend; adaptar testes de componente para comprovar ausência visual em vazio e com dados, manutenção de pago/saldo/elegibilidade e exclusão do mensal/série em dois meses; manter fixture histórica e registrar evidência no README (D4; CA-042).
- [x] 3.3 Atualizar expectativas E2E de tabela diária/histórico nos arquivos afetados (`formularios-vendas.spec.ts`, `demonstracao-inicial.spec.ts`, `relatorios-cobranca.spec.ts` e locais/fixture conforme impacto), escopando seletores dos cinco SVGs; verificar conciliação diária pela série/consulta compacta, correção entre meses, pagamento/status, histórico preservado no detalhe e tabelas sem truncamento, sem remover asserções financeiras; executar testes direcionados e documentar comandos/resultados no commit (D5; CA-042/043).

## 4. RRP-04 — Verificação integrada e publicação isolada

- [x] 4.1 Exercitar cenário sintético integrado com entrada/individual/lote, correção de data entre meses, inativação/Prejuízo/reativação e nomes repetidos; conferir cartões/pizzas/detalhes, total diário, independência das posições e ausência de mutação pela consulta ou atribuição de mês ao histórico sem data; registrar resultados reais (CA-042).
- [x] 4.2 Comparar baseline/final em claro/escuro, 1366×768 e 390×844; medir contraste 4,5:1/3:1, altura diária e overflow global, testar legendas longas, links, teclado/foco, controles diários, tabelas roláveis e legibilidade. Verificar zoom nativo 200% e registrar qualquer impossibilidade como pendência, não como medição; documentar capturas e resultados sem alegar aceite operacional (CA-043). Zoom nativo verificado manualmente pelo usuário em Chrome/Edge a 200%, aprovado nos temas claro e escuro quanto à legibilidade, operação e ausência de overflow horizontal global.
- [x] 4.3 Executar regressão `npm test -- --watch=false`, `npm run test:e2e`, `npm run test:e2e:local` e fixture aplicável, além de `npm run format:check` em `frontend/`; registrar resultados reais, ignorados e bloqueios no README, sem remover cobertura ou ampliar escopo para backend (D5).
- [x] 4.4 Gerar build demonstrativo `npm run build -- --base-href=/TCC-Academia---Programation/` e build local `npm run build -- --configuration local` em `frontend/`; verificar artefatos/rotas/assets do Pages e ausência de dependência da API/segredo no bundle demo, sem alterar workflow/dependências/lockfiles. Documentar que desktop depende de reconciliação futura e nenhum build nativo foi executado aqui (D2/D5).

## 5. RRP-05 — Fechamento rastreável

- [x] 5.1 Conferir PRD/TDD/proposta/delta/design/tasks com o comportamento entregue e evidências sintéticas, executar `openspec validate refinar-relatorios-page --strict` e `git diff --check`; confirmar escopo frontend, todas as verificações aplicáveis e commits por funcionalidade, sem incorporar a Change desktop. Registrar limitações reais; qualquer critério obrigatório ainda pendente mantém esta tarefa/Change aberta. Revisão e validação final concluídas; zoom nativo aprovado manualmente pelo usuário nos dois temas.

## Workflow follow-up

- Somente com implementação autorizada e todas as tarefas/verificações aplicáveis concluídas: sincronizar o delta e arquivar automaticamente pelo fluxo OpenSpec; conferir resultado, inclusive preservação da semântica histórica sem data e precedência sobre a redação antiga do dashboard. Não arquivar Changes anteriores por efeito desta mudança.
- Incluir arquivo e specs sincronizadas na mesma feature branch e abrir um único PR para `main` com `.github/pull_request_template.md`, referências PRD/TDD/SDD, evidências e limites; sem PR antecipado por planejamento ou funcionalidade.
- Merge depende de autorização explícita/revisão exigida. Após integração autorizada, conferir PR/main e execução do workflow Pages/URL, distinguindo deploy frontend demonstrativo de entrega do desktop. Não colocar publicação pós-merge como checkbox que impeça archive pré-PR.
