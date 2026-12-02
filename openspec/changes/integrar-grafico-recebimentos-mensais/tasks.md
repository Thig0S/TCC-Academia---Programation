# Tasks

## 1. Integrar o gráfico à seção mensal

- [ ] 1.1 Reposicionar o gráfico diário existente para dentro da expansão “Recebimentos no mês”, sem duplicação, e ajustar os testes de `relatorios.spec.ts` para localização única e total/série/tabela coerentes.
- [ ] 1.2 Atualizar/verificar os E2E da seção para confirmar resumo recolhido, expansão por teclado, gráfico e tabelas no mesmo conteúdo, mês vazio/selecionado e layout desktop/móvel.

## 2. Verificação integrada

- [ ] 2.1 Executar testes unitários aplicáveis, formatação, build, E2E e validação OpenSpec; registrar os resultados e confirmar ausência de mudanças em cálculo/API.

## Workflow follow-up

- Sincronizar o delta em `relatorios-financeiros` à spec principal após as verificações.
- Arquivar a Change concluída, conferir o resultado e abrir um único PR para `main` conforme o template do repositório; não mesclar sem autorização explícita.
