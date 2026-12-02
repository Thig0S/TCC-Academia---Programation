# Design

## Context

Motivação em `proposal.md`, Why; contrato observável em
`specs/consulta-vendas/spec.md`; decisão central em `docs/tdd/tdd.md`, DEC-050.
PRD RF-064–067 e CA-104–108 sustentam o desenho. Implementação autorizada e
executada na feature; inspeção nativa de zoom 200% foi informada pelo usuário e está
registrada em tasks.md, sem reprodução independente pelo agente.

Inspeção na main `470cb85`: `TabelaVendas` é compartilhada por abertas, quitadas
e administrativas (Inativas/Prejuízo); `VendaResumoLeitura.cliente` já contém
CPF/telefone anuláveis. O detalhe já tem Editar com `origemEdicao: 'detalhe'`
e chave de foco; não é necessário criar nova ação ou rota. Testes de listas
exigem três links/data por linha e E2E acessa Visualizar/Editar diretamente.

Design incluído porque a mudança cruza listas, detalhe/edição e testes de retorno/
foco; explicitar reutilização e migração dos contratos evita trabalho desnecessário.

## Goals / Non-Goals

**Goals:** uma implementação de tabela para quatro coleções; apresentação sem
I/O novo; navegação por ID opaco e retorno/foco existentes; preservar contratos de
leitura, cálculo e de modos. Cobrir novo fluxo sem apagar regressões de edição.

**Non-Goals:** duplicar detalhe/edição, criar nova aba ou menu, alterar validações,
status, modelos de transporte, persistência ou tecnologias. Não incorporar a
Change desktop não integrada, empacotar release nem fazer merge nesta etapa.

## Decisions

### Reutilizar tabela e dados do resumo — DEC-050 / LIST-01

Alterar `frontend/src/app/funcionalidades/vendas/componentes/tabela-vendas/`:
template com CPF/telefone e cabeçalhos novos, sem data/Ações. Expor `formatarCpf`
e `formatarTelefone` de `identificacao.validacoes.ts`, como o detalhe já faz.
Testar nulabilidade por campo antes de formatar; ausência mostra o texto do PRD.
Manter `@for` por ID, legenda, cabeçalhos semânticos e região de scroll focável.
Há oito colunas antes/depois; `colspan=8` permanece correto no vazio interno.

Alternativas rejeitadas: templates específicos por coleção duplicariam contrato;
consultar detalhe por linha criaria I/O dispensável; formatador novo duplicaria
utilitários existentes. Sem dependências novas ou mudanças no resumo.

### Manter semântica financeira e critérios — DEC-050 / LIST-01

Valor Total continua `valorTotalCentavos`, total-base que a tabela atual apresenta,
não `valorTotalEfetivoCentavos`. A spec antiga mencionava efetivo; o delta explicita
a preservação do comportamento observado, pois o pedido não altera finanças.
Parcelas continua `quantidadePaga/quantidadeParcelas`; Saldo continua
`saldoCentavos`. Data fica no modelo/detalhe e nos mecanismos atuais de busca/
ordenação, não mais numa célula. Não alterar seletores, cálculos ou fonte.

### Reutilizar edição no detalhe — DEC-050 / LIST-02

Remover ambos os links da célula de ações, mantendo o link do cliente com array
RouterLink e nome acessível contendo ID. Não tornar linha clicável. No detalhe,
preservar Editar, origem `detalhe`, chave `editar-<id>`, cancelamento e confirmação.
URL direta de edição continua válida: a mudança é de navegação, não autorização.

Sem Editar na tabela, `origem` pode ficar sem uso no componente. Removê-lo e seus
bindings em `listar-vendas.html`, `listar-vendas-quitadas.html` e
`listar-vendas-administrativas.html` se não restar uso; preservar estado de retorno
das páginas e compatibilidade do formulário. Não remover infraestrutura genérica
de retorno/foco apenas porque sai um ponto de entrada.

RouterLink/state foram conferidos na documentação oficial via Context7
(https://angular.dev/api/router/RouterLink, 01/12/2026). A versão indexada 22.2.6
não estava disponível; a documentação corrente não substitui testes locais.
Manter as versões instaladas, sem upgrade incidental.

### Migrar testes por significado — DEC-050 / LIST-02/03

Em `listas-vendas.spec.ts` e testes de administrativas, verificar cabeçalhos/contato
nas quatro rotas e só um link de navegação por linha. Migrar testes que extraem
data da primeira célula para usar a fixture; não trocar uma dependência posicional
por outra. Testar contato conhecido, zeros à esquerda, telefones 10/11 dígitos,
null individual/duplo e preservação dos indicadores.

Revisar E2E em `formularios-vendas.spec.ts`, `demonstracao-inicial.spec.ts`,
`paginacao-fixture.spec.ts`, `refinamento-visual.spec.ts` e demais consumidores
encontrados da tabela/ações. Usar nome acessível do link de cliente e contexto/ID,
não apenas texto de nome para homônimos. Substituir entrada direta por Editar na
linha pelo percurso nome → detalhe → Editar; conservar testes de URL direta,
cancelamento, foco, pagamentos e revisão/incerteza existentes.

## Risks / Trade-offs

- [Contato alarga linhas] → manter fonte/padding e scroll horizontal apenas na
  tabela; testar dois temas, 1366×768, 390×844 e zoom nativo 200%, sem ocultar CPF.
- [Mudança quebra seletores/foco] → migrar navegação E2E e testar retorno ao Editar
  do detalhe; não desabilitar testes antigos para obter sucesso.
- [Especificação antiga exige ações removidas] → delta MODIFIED integral para
  coleções, consulta acessível e fidelidade visual, preservando outros cenários.
- [Capturas expõem contatos] → somente fixtures sintéticas; nenhuma carga real.
- [Maior caminho até editar] → etapa adicional é intencional; não criar atalho
  alternativo na lista que contradiga o pedido.

## Migration Plan

Roadmap: LIST-01 tabela/contatos e testes → LIST-02 navegação/retorno e testes →
LIST-03 regressão visual/E2E/builds e evidências. A revisão dos artefatos e o apply
foram concluídos antes da execução.

Verificações finais executadas em `frontend/`: unitários 596/596 em 48 arquivos, E2E demo 168/168,
E2E local 32/32, fixture de paginação 24/24, build demo/local, Prettier; validação
OpenSpec estrita e `git diff --check` também passaram. O usuário informou resultado
esperado em zoom nativo 200%; atalhos Playwright não alteraram a escala em headless ou
`--headed`, não servindo como reprodução independente da inspeção manual.

Não há migração de dados/API. Entregar o frontend e testes coerentes; atualizar
`frontend/README.md` com novo contrato sem reescrever evidências históricas como
se fossem testes novos. Rollback de eventual implementação consiste em reverter
somente commits desta Change pela feature/PR, sem restaurar banco ou descartar
trabalho alheio. Cada funcionalidade terá commit próprio com testes/docs/tasks.

Após todo o escopo implementado e verificações aplicáveis concluídas: archive
automático conferido e PR único para main usando o template do repositório.
Com 13/13 tarefas concluídas, a Change pode ser sincronizada, arquivada e preparada
para PR. O zoom manual foi informado pelo usuário, sem reprodução independente;
merge continua dependendo de autorização explícita.
