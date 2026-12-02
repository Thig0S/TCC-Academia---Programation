# Tasks

Planejamento somente. Todas as tarefas abaixo permanecem pendentes e exigem novo
pedido de apply após revisão dos artefatos. Referências: PRD RF-064–067/CA-104–108,
TDD DEC-049/LIST-01–03 e `specs/consulta-vendas/spec.md` desta Change.

## 1. LIST-01 — Conteúdo compartilhado das quatro listagens

- [x] 1.1 Alterar `componentes/tabela-vendas/tabela-vendas.html` para Cliente, CPF, Telefone, Valor Total, Parcelas, Saldo, Próximo vencimento e Situação, nessa ordem; retirar Data da venda/Ações e links Visualizar/Editar. Verificar CA-104 com testes de cabeçalhos/células e ausência de ações nas quatro rotas, preservando o link do nome e colspan correto. Verificação: `npm test -- --watch=false --include src/app/funcionalidades/vendas/listas-vendas.spec.ts` (16 testes passaram, incluindo headers/âncoras nas quatro rotas).
- [x] 1.2 Expor os formatadores atuais de identificação em `tabela-vendas.ts`, apresentar contatos conhecidos e “Não informado no legado” para null independente. Verificar CA-105 com CPF/zeros à esquerda, telefone de 10/11 dígitos e ausência de um/ambos os campos, sem novas consultas por linha. Verificação: teste direcionado de listas, 16/16, com valores sintéticos e ausências individuais/duplas nas quatro coleções.
- [x] 1.3 Preservar total-base, pagas/total, saldo, vencimento, situação e selo importado; adaptar `listas-vendas.spec.ts` e testes de administrativas às novas células. Verificar CA-107 com entrada, acréscimos, quitadas e busca por data da fixture (não da primeira célula), mantendo filtros/paginação/estados assíncronos. Verificação: teste direcionado `listas-vendas.spec.ts`, 16/16; data de busca usa fixture e contagem filtrada.
- [x] 1.4 Remover input `origem` da tabela e bindings nas três páginas consumidoras caso fiquem sem uso após retirar Editar, sem apagar infraestrutura de retorno/formulário. Verificar compilação/testes das quatro listas e ausência de bindings inválidos. Verificação: build de teste Angular e 16/16 testes da tabela compartilhada nas quatro rotas.
- [x] 1.5 Atualizar `frontend/README.md` com contrato de colunas/contatos e atualizar tarefas/evidências desta fase, preservando relatos históricos. Verificar coerência com RF-064/065/067 e criar commit específico da funcionalidade com seus testes/documentação somente após verificações aplicáveis passarem. Verificações: `listas-vendas.spec.ts` 16/16; Prettier direcionado será reexecutado após o ajuste de formatação. Commit da funcionalidade registrado após essa conferência.

## 2. LIST-02 — Navegação e edição pelos detalhes

- [ ] 2.1 Adaptar testes de listas/detalhe/edição para nome → detalhe → Editar nas quatro coleções, reutilizando a ação existente com origem `detalhe`. Verificar CA-106 com homônimos e IDs opacos/reservados, nome acessível contextualizado e mesma venda em todas as etapas; manter acesso direto à URL de edição.
- [ ] 2.2 Migrar E2E que dependem de Visualizar/Editar na linha ou índices antigos, incluindo `formularios-vendas.spec.ts`, `demonstracao-inicial.spec.ts`, `paginacao-fixture.spec.ts` e `refinamento-visual.spec.ts`, além dos demais consumidores encontrados. Verificar os testes afetados passando sem ignorá-los e sem trocar seletores por nome ambíguo.
- [ ] 2.3 Cobrir cancelamento com retorno/foco no Editar do detalhe e confirmação válida refletida nas listas, preservando finanças, validações, revisão, conflito e incerteza existentes. Verificar CA-106 por testes de componente e E2E nos fluxos demo/local aplicáveis.
- [ ] 2.4 Documentar percurso de edição e seus limites no `frontend/README.md`, registrar resultados reais desta fase e criar commit próprio com testes/docs/tasks após verificações aplicáveis. Verificar que não ficou instrução vigente exigindo Editar/Visualizar nas linhas; relatos históricos devem ser identificados, não reescritos como novos resultados.

## 3. LIST-03 — Verificação integrada e evidências

- [ ] 3.1 Verificar CA-108 nas quatro listas, dois temas e viewports 1366×768/100% e 390×844: teclado/Enter no nome, foco, cabeçalhos, contatos, região de scroll e paginação; nas listas compactas, dez linhas padrão sem scroll vertical da página. Registrar capturas/resultados somente sintéticos, preservando fonte/padding e scroll horizontal restrito à tabela.
- [ ] 3.2 Executar inspeção em zoom nativo 200% e conferir leitura/foco sem campos ocultos ou corte da página. Registrar método/resultado real separadamente da emulação de viewport; se inviável, manter a tarefa pendente com bloqueio explícito, sem alegar aceite ou concluir a Change.
- [ ] 3.3 Executar em `frontend/`: `npm test -- --watch=false`, `npm run test:e2e`, `npm run test:e2e:local` e `npm run test:e2e:paginacao-fixture`. Verificar regressões de consulta/paginação 0/1/11/21 e edição/pagamentos mantendo os testes existentes, registrando comandos, resultados e falhas/limites reais.
- [ ] 3.4 Executar build demo (`npm run build`), build local conforme `angular.json` e `npm run format:check`; validar a Change com `openspec validate alteracao-listagem-vendas --strict` e conferir `git diff --check`. Registrar evidências CA-104–108, coerência PRD/TDD/SDD e arquivos alterados restritos ao escopo, sem alegação de teste desktop ou dados reais.

## Workflow follow-up

- Criar commits de verificação/documentação independentes quando coerentes, sem acumular funcionalidades; seguir tipo e descrição objetiva em português. Não incluir trabalho de outra Change.
- Somente após todas as tarefas autorizadas e verificações aplicáveis concluídas, arquivar automaticamente com o fluxo archive do OpenSpec e conferir o resultado e a sincronização de `consulta-vendas`.
- Abrir um único PR da feature para main usando `.github/pull_request_template.md`, com PRD/TDD/SDD arquivada, escopo e verificações reais/limitações; não abrir por planejamento pronto ou com tarefas pendentes. Merge apenas com autorização explícita.
