# Formato padronizado de importação — v1

Documento técnico da Change `importacao-planilha`. O formato e seu gerador são
implementados para fixtures sintéticas; preparação, conferência e importação de
qualquer planilha preenchida, especialmente dados reais, continuam pendentes de
autorização própria. O modelo gerado contém somente cabeçalhos.

## Regras gerais

- XLSX normal, sem macros. As abas e cabeçalhos devem manter exatamente a ordem e a
  grafia abaixo; linha 1 contém cabeçalhos e dados começam na linha 2.
- Campos `texto` e códigos devem ser células de texto. IDs, CPF e telefone jamais
  devem ser gravados como números. CPF e telefone vazios significam desconhecidos
  explicitamente no legado, não dados a inferir.
- `inteiro` e valores em centavos são números inteiros, sem arredondamento. Datas são
  texto ISO civil `yyyy-MM-dd`, nunca serial do Excel, hora ou UTC.
- Booleanos usam texto exato `true` ou `false`. Campos opcionais desconhecidos ficam
  como células vazias, nunca `0`, texto sentinela ou data mínima.
- Texto pode usar célula compartilhada, inline ou texto explícito; valores numéricos
  devem ser células numéricas inteiras. Não converter texto em número, serial em data,
  nem `0`/vazio em texto sentinela. O leitor estrutural preserva IDs e contatos como
  texto e representa desconhecidos opcionais como `null`.
- Não usar fórmulas, macros, links externos nem células mescladas. Não adicionar
  abas/colunas ou reinterpretar texto livre/cores do XLSX original.
- Limites aplicados pelo leitor: 20 MiB para o arquivo ZIP, 200 MiB descomprimidos
  no conjunto, 100.000 linhas com conteúdo e 32.000 caracteres por célula. Excedentes
  são recusados integralmente, sem truncar. Partes XML são verificadas sem DTD ou
  resolução externa; o pacote não é extraído no disco.
- IDs de origem são opacos, textuais, não vazios e únicos por tipo dentro do lote.
  `loteId` não contém nome, CPF, telefone ou outro dado pessoal.
- O campo `versaoFormato` de cada linha de `Lote` é texto exato `1`; versão ou
  cabeçalhos divergentes e colunas extras são recusados, sem adaptação silenciosa.

## Abas e cabeçalhos exatos

### `Lote`

Cada linha repete versão e metadados idênticos. Deve haver exatamente sete linhas de
resumo: uma `Global`, quatro `Aba` (mesmo quando uma aba não tiver registros) e duas
`Status` (`Ativo` e `Prejuizo`).

| Ordem | Cabeçalho | Tipo e regra |
| ---: | --- | --- |
| 1 | `versaoFormato` | Texto obrigatório, exatamente `1` |
| 2 | `loteId` | Texto opaco obrigatório |
| 3 | `dataReferencia` | Data ISO obrigatória em que a situação/cor observada foi conferida |
| 4 | `identificadorVersaoOrigem` | Texto obrigatório escolhido pelo preparador, sem dados pessoais |
| 5 | `escopoConferencia` | Texto: `Global`, `Aba` ou `Status` |
| 6 | `codigoEscopo` | `GLOBAL`; código de aba original; ou `Ativo`/`Prejuizo`, conforme escopo |
| 7 | `linhasOriginaisConferidas` | Inteiro positivo para `Aba`; vazio para `Global` e `Status` |
| 8 | `quantidadeVendas` | Inteiro não negativo |
| 9 | `quantidadeParcelas` | Inteiro não negativo |
| 10 | `quantidadeRecebimentos` | Inteiro não negativo |
| 11 | `totalBaseCentavos` | Inteiro não negativo em centavos |
| 12 | `totalRecebidoDatadoCentavos` | Inteiro não negativo em centavos |
| 13 | `totalRecebidoSemDataCentavos` | Inteiro não negativo em centavos |
| 14 | `totalAcrescimosCentavos` | Inteiro não negativo em centavos |

Para `Aba`, os totais financeiros incluem contratos canônicos cuja origem foi
atribuída àquela aba; duplicatas conferidas em outra aba não contam novamente. Para
`Status`, os valores agregam somente o status informado. O resumo global deve
reconciliar com ambos os agrupamentos. `linhasOriginaisConferidas` é a quantidade de
linhas não vazias revisadas e mapeadas na aba original; será comparada ao mapa
`Origens`, mas não prova automaticamente que a planilha foi inventariada por completo.

### `Vendas`

| Ordem | Cabeçalho | Tipo e regra |
| ---: | --- | --- |
| 1 | `vendaOrigemId` | Texto opaco único e obrigatório |
| 2 | `nome` | Texto obrigatório |
| 3 | `cpf` | Texto; vazio somente quando desconhecido no legado |
| 4 | `telefone` | Texto; vazio somente quando desconhecido no legado |
| 5 | `descricao` | Texto opcional |
| 6 | `dataVenda` | Data ISO obrigatória |
| 7 | `temEntrada` | Texto booleano `true`/`false` |
| 8 | `origemAdministrativa` | Código de uma das quatro abas originais abaixo |

### `Parcelas`

| Ordem | Cabeçalho | Tipo e regra |
| ---: | --- | --- |
| 1 | `parcelaOrigemId` | Texto opaco único e obrigatório |
| 2 | `vendaOrigemId` | Texto que referencia `Vendas` |
| 3 | `numero` | Inteiro positivo; parcela 1 é a entrada quando houver |
| 4 | `valorBaseCentavos` | Inteiro positivo em centavos |
| 5 | `vencimento` | Data ISO obrigatória |
| 6 | `situacaoConferidaOrigem` | Texto: `Paga`, `Atrasada` ou `Pendente`, conferido em `dataReferencia` |

O estado é evidência conferida da origem: verde→`Paga`, vermelho→`Atrasada`, branco
ou sem cor→`Pendente`. Ele não substitui pagamentos/alocações comprovados e não fixa
a situação futura, calculada pelo vencimento e pela referência atual da aplicação.
Na validação do lote, `Paga` exige alocação integral; sem alocação, `Atrasada` exige
vencimento anterior a `dataReferencia`, enquanto `Pendente` exige vencimento na
referência ou posterior. A regra confere o texto preparado e não infere recebimentos.

### `Recebimentos`

| Ordem | Cabeçalho | Tipo e regra |
| ---: | --- | --- |
| 1 | `recebimentoOrigemId` | Texto opaco único e obrigatório |
| 2 | `vendaOrigemId` | Texto que referencia `Vendas` |
| 3 | `ordemRegistro` | Inteiro positivo, ordem histórica estável por venda |
| 4 | `tipo` | Texto: `Entrada` ou `Historico` |
| 5 | `valorRecebidoCentavos` | Inteiro positivo comprovado; nunca vazio |
| 6 | `data` | Data ISO ou vazio se não comprovada |
| 7 | `forma` | `Dinheiro`, `Pix`, `CartaoDebito`, `CartaoCredito` ou vazio se não comprovada |

Quando `temEntrada=true`, deve existir exatamente um recebimento `Entrada`, alocado
exclusivamente à parcela 1 e liquidando exatamente sua base; data conhecida deve
coincidir com `dataVenda`. Histórico pode alocar uma ou mais parcelas. Cada valor total deve corresponder
às alocações efetivas; valor sem comprovação bloqueia a carga. Ausência de data ou
forma não cria valor, data sentinela ou meio presumido.

### `Alocacoes`

| Ordem | Cabeçalho | Tipo e regra |
| ---: | --- | --- |
| 1 | `recebimentoOrigemId` | Texto que referencia `Recebimentos` |
| 2 | `parcelaOrigemId` | Texto que referencia `Parcelas` da mesma venda |
| 3 | `valorRecebidoAlocadoCentavos` | Inteiro positivo em centavos |
| 4 | `ordem` | Inteiro positivo, ordem estável por recebimento |

Não há baixa parcial: alocações liquidam integralmente bases comprovadas. Excesso é
acréscimo explícito. Uma parcela não pode ser liquidada duas vezes; a soma das
alocações de um recebimento precisa reconciliar com seu valor comprovado.

### `Origens`

Uma linha para cada linha original não vazia revisada, incluindo cabeçalhos auxiliares,
anotações e duplicatas. A pessoa que prepara confirma a cobertura; o importador não
abre o XLSX original.

| Ordem | Cabeçalho | Tipo e regra |
| ---: | --- | --- |
| 1 | `abaOriginal` | Código de uma das quatro abas abaixo |
| 2 | `linhaOriginal` | Inteiro positivo, linha física na aba original |
| 3 | `tipoRegistro` | `Venda`, `Parcela`, `Recebimento` ou `Outro` |
| 4 | `vendaOrigemId` | Texto opaco ou vazio quando não aplicável |
| 5 | `parcelaOrigemId` | Texto opaco ou vazio quando não aplicável |
| 6 | `recebimentoOrigemId` | Texto opaco ou vazio quando não aplicável |
| 7 | `decisao` | `Incluir`, `DuplicataConferida` ou `NaoFinanceira` |
| 8 | `abaCanonica` | Código da aba/linha incluída, obrigatório somente para duplicata |
| 9 | `linhaCanonica` | Inteiro positivo, obrigatório somente para duplicata |
| 10 | `justificativaCodigo` | `Cabecalho`, `Anotacao`, `LinhaAuxiliar`, `LinhaVazia`, `Outro` ou vazio |

`tipoRegistro` determina o ID principal canônico da linha `Incluir` (`Venda` usa vendaId,
`Parcela` usa parcelaId e vendaId, `Recebimento` usa recebimentoId e vendaId). Outros IDs
financeiros preenchidos são referências relacionadas, devem existir e apontar para a
mesma venda, mas não criam outra inclusão canônica. `DuplicataConferida` aponta para a
linha `Incluir` canônica do mesmo tipo/ID e não gera registro adicional. `NaoFinanceira`
não possui IDs financeiros e exige justificativa. Nomes/data/CPF nunca identificam ou
fundem vendas automaticamente.

A inclusão canônica de uma venda deve estar na aba indicada em `origemAdministrativa`.
Totais por aba agrupam venda, parcelas, recebimentos e acréscimos por essa origem da
venda; a origem física de uma linha de parcela/recebimento pode estar em outra aba.
Para conferência, cada coordenada física `(abaOriginal, linhaOriginal)` aparece uma vez;
`linhasOriginaisConferidas` é comparado à quantidade de coordenadas do mapa daquela aba.

## Códigos das abas originais

| Código no formato | Aba na fonte | Status aplicado |
| --- | --- | --- |
| `ControlePorFora` | `CONTROLE POR FORA` | `Ativo` |
| `PrejuizosParaLancamento2026` | `PREJUIZOS PARA LANÇAR 2026` | `Prejuizo` |
| `PrejuizosJaLancados` | `PREJUIZOS JÁ LANÇADOS` | `Prejuizo` |
| `JaEncerrados` | `JÁ ENCERRADOS` | `Ativo`, com quitação comprovada |

`Inativo` não é importado dessas abas; vendas excluídas da fonte não são reconstruídas.
`JaEncerrados` com saldo diferente de zero e `Prejuizo` quitado bloqueiam a conferência.

## Preparação humana

1. Preservar o original e criar um modelo vazio em caminho novo. Nunca usar o modelo
   sobre o XLSX original ou uma cópia preenchida existente.
2. Inventariar manualmente as quatro abas, identificar cada contrato por blocos e
   reinício de PC e resolver reaparições entre abas. Não usar nome/data como chave.
3. Separar nome, CPF e telefone conhecidos; manter desconhecidos vazios sem inventar.
   A identificação é específica por venda, não cadastro mestre.
4. Registrar uma parcela por linha, com vencimento/base comprovados e evidência
   textual conferida. PC é o número da parcela; entrada é PC 1 e entra uma vez na soma.
5. Registrar pagamentos e alocações comprovados. Valor ausente bloqueia; data/forma
   podem ficar vazias quando desconhecidas. Conferir acréscimos explicitamente.
6. Preencher o mapa `Origens` para cada linha não vazia revisada, marcar duplicatas
   apontando à linha canônica e justificar anotações/linhas não financeiras por código.
7. Preencher os sete escopos de conferência em `Lote`; valores por fonte/status não
   devem contar a mesma venda mais de uma vez. Comparar as somas a uma revisão humana.
8. Não enviar planilhas preenchidas, relatórios pessoais, capturas ou backups ao Git,
   logs públicos ou evidências compartilhadas. Testes e exemplos usam dados fictícios.

O número de linhas declaradas e as somas são controles cruzados do lote preparado, não
prova automática de completude contra a fonte. Casos ambíguos permanecem bloqueados
até decisão/conferência local. Carga de dados reais precisa de autorização separada.

## Diagnósticos semânticos sintéticos

O validador informa códigos, aba/linha/coluna da cópia padronizada e não inclui valores
de célula nem caminhos pessoais. Exemplos gerados apenas com fixtures sintéticas:

| Código | Localização ilustrativa | Significado |
| --- | --- | --- |
| `venda-origem-inexistente` | `Parcelas`, linha 2, `vendaOrigemId` | parcela aponta para venda ausente |
| `origem-inclusao-ausente` | `Recebimentos`, linha 2, `recebimentoOrigemId` | entidade não tem inclusão canônica em `Origens` |
| `situacao-conferida-divergente` | `Parcelas`, linha 2, `situacaoConferidaOrigem` | situação textual não coincide com alocação/referência |
| `total-conferencia-divergente` | `Lote`, linha 1, `totalBaseCentavos` | total declarado difere das entidades vinculadas |

Esses exemplos descrevem diagnósticos do validador interno e da CLI `validar`/`previa`;
não constituem resultado de uma planilha operacional nem autorização de carga.

## Digest e prévia em memória

A biblioteca calcula digest SHA-256 sobre uma representação JSON UTF-8 tipada e
determinística do conteúdo das seis abas: strings permanecem texto, números inteiros
permanecem números, booleanos permanecem booleanos, datas usam `yyyy-MM-dd`, `null` é
distinto de texto vazio e a posição física da linha não integra a identidade. A ordenação
é definida por chaves/ordens do contrato, com desempate ordinal pelos campos restantes.
Assim, reempacotar o XLSX ou reordenar linhas sem mudar o conteúdo não altera o digest;
alterar campo contratual altera a identidade.

A prévia em memória apresenta `loteId`, `dataReferencia`, digest, contagens e totais para
Global, as quatro abas administrativas e os status Ativo/Prejuízo, além de erros e do
aviso `completude-original-depende-de-conferencia-humana`. Os diagnósticos são snapshots
somente leitura. Os comandos CLI `validar` e `previa` não recebem caminho de banco nem
criam, migram ou alteram SQLite. A gramática de aplicação/consulta/backup/restauração e o
runbook sintético estão em [README.md](README.md); completude contra a fonte ainda exige
conferência humana das linhas e totais. Nenhuma planilha real foi carregada.
