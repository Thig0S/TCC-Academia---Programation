# Design

## Context

O shell usa uma grade com barra lateral e área principal. Os templates de Visão Geral e das listagens ocupam a largura disponível; o template de vendas administrativas atende tanto Prejuízo quanto Inativas. A barra lateral é configurada por uma lista de rotas, e `/vendas/nova` já carrega o formulário existente.

## Goals / Non-Goals

**Goals:** centralizar os quatro blocos selecionados em relação à área principal; preservar largura fluida, leitura interna, temas e acessibilidade; tornar o cadastro um destino lateral direto.

**Non-Goals:** alterar Inativas, criar rota/formulário, mudar a ação “Nova venda”, modificar dados/regras/API, atualizar o deploy remoto ou fazer commits.

## Decisions

1. Aplicar uma classe reutilizável ao contêiner raiz de cada página selecionada, com largura de 100%, `max-width: 80rem` e margens horizontais automáticas. O espaço de conteúdo continua governando a largura; não se deve centralizar em relação ao viewport inteiro. Textos, tabelas e controles mantêm alinhamento natural. Na tela administrativa compartilhada, aplicar a classe somente quando o status for Prejuízo, usando o dado de rota já existente.
2. Adicionar “Cadastrar Venda” no array principal imediatamente depois de Visão Geral, com `rota: '/vendas/nova'` e ícone SVG inline de formulário/criação. Reutilizar os mecanismos atuais de `routerLinkActive`; como o link de Vendas é de rota exata, usar seletor CSS relacional `:has()` para manter o destaque visual contextual de Vendas quando Cadastrar Venda está ativo. Não marcar “Vendas” como a página atual do cadastro; `aria-current="page"` fica no link exato de cadastro, com foco existente preservado.
3. Preservar a ação de cadastro existente na lista de Em aberto e as outras entradas/saídas de navegação.
4. Cobrir o novo link com os testes Angular de shell/rotas e a centralização com E2E geométrico em 1920×1080, 1366×768 e 390×844, nos temas claro e escuro. Comparar o centro do bloco com o centro da área principal, conferir o limite de largura, margens laterais em viewport estreito, ausência de overflow e alinhamento interno. Usar o mecanismo de dados sintéticos já estabelecido pelos testes.
5. Executar regressão aplicável de testes, formatação e build do frontend, incluindo configuração de base path do GitHub Pages, sem publicar remotamente.

## Risks / Trade-offs

- `80rem` é o limite visual especificado pelo desenho; conferir screenshots/geometria para garantir que tabelas largas não percam usabilidade. O bloco pode crescer até esse limite, e tabelas conservam seu tratamento responsivo existente.
- A tela administrativa é compartilhada com Inativas; condicionar pela rota/status evita alterar a página fora do escopo.
- O link adicional aumenta a navegação lateral; o destino usa a rota atual, sem duplicar formulário ou comportamento de cadastro.

## Migration Plan

Sem migração de dados ou mudança de rota. Aplicar os templates e navegação, adicionar/ajustar testes, validar os critérios visuais e executar os builds. A avaliação permanece local na branch `deploy/github-pages`; não fazer commit sem nova autorização e não executar deploy.

## Open Questions

Nenhuma decisão bloqueante em aberto. A interpretação de centralização do bloco foi confirmada no Harness.
