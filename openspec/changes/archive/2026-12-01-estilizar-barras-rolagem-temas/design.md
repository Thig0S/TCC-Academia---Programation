# Design

## Context

Ver `proposal.md` para motivação. O tema ativo está em `app-root[data-tema]`, alternado em memória; `frontend/src/styles.css` é carregada globalmente. A raiz do documento é necessária para estilizar a barra do viewport, enquanto regiões internas herdam a cor padrão da scrollbar.

## Goals / Non-Goals

**Goals:**
- Aplicar a paleta ao viewport e às regiões roláveis em ambas as implementações de scrollbar.
- Manter tamanhos e interações nativos e permitir verificação automática da troca de tema.

**Non-Goals:**
- Criar lógica de rolagem, alterar componentes, controlar posição, forçar barras sempre visíveis ou mudar outras superfícies nativas.

## Decisions

1. Selecionar o tema na raiz com `html:has(app-root[data-tema=...])`. Isso permite que o tema já existente estilize a scrollbar do viewport e que variáveis herdadas alcancem as áreas internas; espelhar o atributo no documento via código acrescentaria estado e sincronização desnecessários.
2. Definir `scrollbar-color` no elemento raiz e usar pseudo-elementos `::-webkit-scrollbar-*` para trilho/indicador nos navegadores que os implementam. Não definir dimensões da barra. A superfície transparente deixa cada região mostrar seu próprio fundo; cores de indicador usam os tons de borda de controle existentes.
3. Envolver as regras customizadas em `@media (forced-colors: none)`. Em alto contraste, o navegador e o sistema mantêm o controle da representação nativa em vez de receber cores fixas.
4. Adicionar um teste E2E em `refinamento-visual.spec.ts` que compara os valores calculados na raiz e em conteúdo descendente após alternar o tema, e verifica a aparência nativa ao emular alto contraste. Build e formatação verificam a integração da folha global.

## Risks / Trade-offs

- Motores ou versões antigos sem `:has()` → a regra customizada não se aplica e a scrollbar nativa continua funcional; os navegadores atuais suportados incluem `:has()`.
- Sistemas configurados para ocultar barras ou exibir sobreposição → o CSS não deve substituir essa preferência; a aparência pode variar conforme o sistema operacional.
- Alterações futuras nas cores dos temas podem reduzir contraste → manter a checagem de cores no E2E e revisar contraste ao mudar a paleta.

## Migration Plan

Sem migração de dados, dependências ou configuração. A alteração pode ser revertida removendo as regras globais adicionadas; a rolagem nativa permanece disponível antes e depois. Arquivar a Change somente após as verificações e a sincronização da spec.
