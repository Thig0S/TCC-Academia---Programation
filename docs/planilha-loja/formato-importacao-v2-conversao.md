# Formato de importação v2 e pacote de conversão

Especificação técnica versionada da Change `dados-planilha`. Todos os nomes e
conteúdos de exemplo abaixo são sintéticos. Este contrato não declara dados da
carteira conferidos, não aprova uma seleção e não autoriza carga real.

## Contrato padronizado v2

XLSX normal, sem macro, links externos, fórmulas ou células mescladas. Cabeçalhos,
ordem, tipos e regras das abas financeiras `Vendas`, `Parcelas`, `Recebimentos` e
`Alocacoes` são os mesmos do [v1](formato-importacao-v1.md). `Lote` mantém as 14
colunas v1 na ordem existente e acrescenta as quatro colunas abaixo. `Origens` v2
descreve somente coordenadas físicas selecionadas; `VinculosOrigens` permite vários
vínculos tipados por coordenada.

### `Lote` — campos adicionais ao v1

| Ordem após as colunas v1 | Cabeçalho | Tipo e regra |
| ---: | --- | --- |
| 15 | `finalidade` | Texto exato `Avaliacao` |
| 16 | `escopoSelecao` | Texto exato `Parcial` ou `Integral`, aprovado separadamente |
| 17 | `hashFonteSha256` | Texto hexadecimal SHA-256 da cópia-fonte |
| 18 | `digestManifestoSha256` | Texto hexadecimal SHA-256 do manifesto fechado |

Todas as linhas repetem os mesmos metadados e `versaoFormato` é texto exato `2`.
Continuam existindo exatamente sete escopos, nesta ordem: `Global/GLOBAL`,
`Aba/ControlePorFora`, `Aba/PrejuizosParaLancamento2026`,
`Aba/PrejuizosJaLancados`, `Aba/JaEncerrados`, `Status/Ativo` e
`Status/Prejuizo`. As quatro linhas `Aba` são obrigatórias mesmo quando uma aba não
tem venda selecionada; nessa situação, contagens/totais da aba são zero e
`linhasOriginaisConferidas` também pode ser zero. Esse campo conta coordenadas
distintas presentes em `Origens`, não vínculos.

O lote de avaliação precisa conter ao menos uma venda selecionada no escopo global.
Zero vendas globais não é uma carteira vazia válida para abrir avaliação. Uma seleção
parcial pode ter zero vendas numa aba específica. Totais dos sete resumos incluem
somente entidades aprovadas no lote; cobertura e exclusões ficam no manifesto privado,
nunca são representadas por zero financeiro presumido.

### `Origens`

Uma linha por coordenada física do lote selecionado, chave `(abaOriginal,
linhaOriginal)`. Cabeçalhos:

| Ordem | Cabeçalho | Tipo e regra |
| ---: | --- | --- |
| 1 | `abaOriginal` | Código de uma das quatro abas do v1 |
| 2 | `linhaOriginal` | Inteiro positivo, coordenada física |
| 3 | `decisao` | `Incluir`, `DuplicataConferida` ou `NaoFinanceira` |
| 4 | `justificativaCodigo` | Código permitido ou vazio |

Exclusões/pendências financeiras permanecem apenas no manifesto de seleção; não
podem ser rotuladas `NaoFinanceira` para acomodar a seleção. Linhas não financeiras
exigem decisão e justificativa conferidas. Coordenada selecionada aparece uma vez,
mesmo que suporte diversas entidades.

### `VinculosOrigens`

Cada vínculo refere uma coordenada existente em `Origens`. Colunas exatas:

| Ordem | Cabeçalho | Tipo e regra |
| ---: | --- | --- |
| 1 | `abaOriginal` | Código de uma das quatro abas |
| 2 | `linhaOriginal` | Inteiro positivo |
| 3 | `tipoRegistro` | `Venda`, `Parcela` ou `Recebimento` |
| 4 | `entidadeOrigemId` | Texto opaco, não vazio |
| 5 | `papel` | `Canonica`, `Relacionada` ou `Duplicata` |
| 6 | `abaCanonica` | Aba do vínculo canônico |
| 7 | `linhaCanonica` | Linha física do vínculo canônico |

Cada entidade incluída tem exatamente um vínculo `Canonica`. `Relacionada` associa
outra entidade da mesma linha sem duplicar seu valor. `Duplicata` aponta para o vínculo
canônico do mesmo tipo e ID. Unicidade do vínculo: `(abaOriginal, linhaOriginal,
tipoRegistro, entidadeOrigemId, papel)`; uma linha física pode assim sustentar, por
exemplo, venda, parcela e recebimento diferentes. Contagens de linhas usam
coordenadas distintas `(abaOriginal, linhaOriginal)`, não a quantidade de vínculos.

## Pacote de revisão `trabalho-v1`

O comando de preparação cria um diretório novo e privado, sem SQLite:

```text
<pacote>/fonte.xlsx       cópia byte a byte da entrada
<pacote>/trabalho.xlsx    arquivo revisável local
<pacote>/manifesto.json   inventário/propostas inicial, não autoridade de aprovação
```

`trabalho.xlsx` contém abas `Controle`, `Candidatos`, `Vendas`, `Parcelas`,
`Recebimentos`, `Alocacoes`, `Linhas` e `Vinculos`. As quatro abas financeiras seguem
os cabeçalhos de revisão definidos no arquivo; permanecem vazias no pacote inicial.
Cada linha não vazia do original aparece em `Linhas` com coordenada, candidato opaco
inicial em estado `Revisar` e `conteudoOriginalJson` contendo células brutas,
coordenadas, tipos e estilos para conferência local. Isso pode incluir dados pessoais
e deve ser protegido como a cópia `fonte.xlsx`. A exportação futura reconstrói e
valida um manifesto fechado; não confia em JSON editável em paralelo.

| Aba | Campos de revisão (ordem) |
| --- | --- |
| `Controle` | `versaoTrabalho`, `hashFonteSha256`, `dataReferencia`, `pacoteId` |
| `Candidatos` | `candidatoId`, `decisao` (`Revisar`/`Incluir`/`Excluir`), `motivoCodigo`, `vendaOrigemId` |
| `Linhas` | `abaOriginal`, `linhaOriginal`, `classificacao`, `candidatoId`, `motivoCodigo`, `conteudoOriginalJson` |
| `Vinculos` | `abaOriginal`, `linhaOriginal`, `tipoRegistro`, `entidadeOrigemId`, `papel`, `abaCanonica`, `linhaCanonica` |

As abas financeiras `Vendas`, `Parcelas`, `Recebimentos` e `Alocacoes` usam exatamente
os cabeçalhos do contrato v1, para preservar tipos e passar as mesmas regras do domínio.
Ao exportar, só são convertidas linhas associadas a candidatos incluídos; valores
incompletos de contratos excluídos não são transformados em zeros nem bloqueiam a
seleção parcial.

IDs são opacos e não derivados de nome/CPF/telefone. A revisão pode conter dados
pessoais e deve permanecer fora do Git, do bundle frontend, de logs e de evidências
públicas. Células textuais são serializadas como texto, nunca fórmulas.

O manifesto fechado `ManifestoSelecaoPlanilhaV1` registra versão, pacote, escopo da
seleção, hash da fonte, data civil de referência, digest dos dados financeiros
tipados, decisão/motivo de candidatos, mapa completo de coordenadas, vínculos,
sete resumos e digest canônico. `Classificacao` distingue
`Incluir`, `DuplicataConferida`, `NaoFinanceira` e `ExcluirPendente`; as últimas
mantêm motivo e não viram linhas financeiras. Campos públicos tipados correspondem a
`LinhaManifestoSelecaoPlanilhaV1` e `ResumoManifestoSelecaoPlanilhaV1` no backend.

Exemplo sintético ilustrativo (não representa uma entrada aprovada):

```json
{
  "hashFonteSha256": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
  "dataReferencia": "2026-11-30",
  "linhas": [
    { "abaOriginal": "ControlePorFora", "linhaOriginal": 7, "classificacao": "Incluir", "candidatoId": "cand-sintetico-01", "motivoCodigo": null },
    { "abaOriginal": "ControlePorFora", "linhaOriginal": 8, "classificacao": "ExcluirPendente", "candidatoId": "cand-sintetico-02", "motivoCodigo": "pagamento-sem-comprovacao" }
  ],
  "resumos": [],
  "digestManifestoSha256": "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb"
}
```

No arquivo final, `resumos` contém os sete itens na ordem definida acima; o exemplo
usa lista vazia apenas para não insinuar totais aprovados. Digest real é calculado
canonicamente, não copiado dos valores ilustrativos.

## Comandos

Executar em cópia sintética durante desenvolvimento. Caminhos são absolutos e cada
destino deve ser novo; preparação/exportação não iniciam API nem acessam SQLite.

```text
VendasEmAberto.Importador preparar-original <origem.xlsx> <diretorio-novo> <referencia-ISO>
VendasEmAberto.Importador exportar-selecao <diretorio-trabalho> <diretorio-novo>
VendasEmAberto.Importador modelo-v2 <destino.xlsx>
```

`modelo <destino.xlsx>` continua produzindo v1. `validar` e `previa` selecionam o
contrato estrutural pela versão; v2 exige `manifesto.json` ao lado do XLSX e valida
origens/vínculos contra esse manifesto. Para v2, `aplicar` aceita
`--manifesto <json-absoluto>` para indicar explicitamente o arquivo vinculado; sem a
flag, usa `manifesto.json` adjacente ao XLSX. Antes da transação, lote, digest
canônico do XLSX, hash-fonte, digest do manifesto e vínculos são revalidados. A
confirmação é uma ação local explícita por loteId/digest/revisão, não aprovação de
equipe nem autorização para usar a fonte real; v1 mantém seu digest/canonicalização.
`preparar-original` está ligado à CLI. Seu código zero significa
apenas que o pacote privado foi criado; decisões continuam `Revisar`, sem aprovação
de equipe, criação de lote, aplicação ou acesso ao SQLite. Não executar contra a fonte
real sem autorização específica para essa etapa.

O leitor v2 usa o mesmo limite/proteção de pacote do leitor v1, mas valida cabeçalhos
e tipos contra `ContratoPlanilhaImportacaoV2` e exige a versão textual `2` em todas
as linhas de lote. A semântica valida exatamente sete resumos, inclusive abas com
zero coordenadas, coordenadas físicas únicas, entidades existentes, vínculos tipados,
uma origem canônica e alvos relacionados/duplicados coerentes. O manifesto adjacente
é verificado pelo digest canônico, hash-fonte, digest financeiro e igualdade de
coordenadas/vínculos exportados. O canonicalizador v2 é separado; nenhum código
reescreve o digest v1.

`exportar-selecao <diretorio-trabalho> <diretorio-novo>` valida as decisões e regras
financeiras selecionadas, grava `lote-v2.xlsx` e o manifesto fechado em destino novo,
sem abrir SQLite. Código zero confirma apenas a geração dos arquivos. A equipe ainda
precisa aprovar separadamente hashes/digests e sete totais; não há assinatura, gate de
aprovação ou aplicação automática.

O validador estrutural de revisão confere a identidade SHA-256 da cópia, o esquema
exato das abas de trabalho, decisão de cada candidato, classificação de cada linha,
referências de coordenadas/vínculos, justificativas, duplicatas com canônica e cobertura
integral contra todas as linhas não vazias da fonte. Inclusão exige estado coerente,
ausência de motivo pendente e vínculo canônico; todo o grupo atribuído ao candidato
compartilha uma única decisão. `NaoFinanceira` só é aceito para coordenada sem conteúdo
em A:G e ainda exige justificativa explícita. A validação é local e estrutural, não
aprova verdade financeira nem substitui a revisão do solicitante/equipe. O responsável
solicitante deve conferir candidatos, ambiguidades e seleção; a equipe deve aprovar
separadamente hash da fonte, digest do manifesto/lote e totais antes de qualquer carga.

### Persistência v2 e migração local

O schema adiciona metadados opcionais ao lote (todos nulos em v1), e tabelas novas
`OrigensFisicasImportacaoV2`, `VinculosOrigensImportacaoV2` e
`TotaisLoteImportacaoV2`. A tabela `OrigensImportacao` e os resumos v1 permanecem
inalterados; a tabela de totais v2 permite zero coordenadas numa aba selecionada sem
enfraquecer a constraint v1. Coordenadas físicas são únicas por lote, enquanto os
vínculos admitem múltiplas entidades numa coordenada e possuem FKs para origem e
canônica.

Antes de iniciar uma versão que aplique migrations, faça e verifique backup pelo
procedimento de backup já documentado. A migration v2 preserva lotes e dados v1,
adiciona esquema aditivo e não converte lote antigo em v2. Não há downgrade: em caso
de rollback, pare o processo e restaure um backup verificado com uma versão compatível;
nunca remova tabelas/metadados v2 manualmente. A migration apenas prepara o schema;
nenhuma seleção é aplicada automaticamente nesta etapa.

## Limites e aceite

Leitura do original é separada da leitura padronizada: não modifica a fonte, não
executa fórmulas, não infere valores de pagamento por cor e não funde contratos por
nome/CPF/data. Casos ambíguos exigem revisão ou exclusão integral do contrato.
Solicitante revisa candidatos; equipe aprova hash da fonte, digest do manifesto/lote,
seleção e totais antes de qualquer carga. Testes e exemplos são sintéticos; validação
estrita do lote não constitui aceite financeiro/contábil nem autorização de dados reais.

### Leitura estrutural do original

O leitor estrutural separado aceita apenas `.xlsx` normal e as quatro abas conhecidas;
preserva os valores brutos em memória local, números de linha, referências/tipos de
célula, índices de estilo, conteúdo auxiliar fora de A:G e intervalos mesclados. Não
interpreta os sete cabeçalhos, dados financeiros, fórmulas, datas, estilos ou status.
Linha/célula apenas formatada sem valor não integra o inventário. Cabeçalho repetido
é preservado como linha para revisão posterior. A fonte é aberta em modo read-only e
não é copiada nem alterada por essa operação.

Recusas estruturais: caminho/extensão incompatível ou ausente; arquivo não XLSX,
pacote ZIP/XML inválido, criptografado ou com DTD; extensão/parte macro; fórmula em
célula ou nome definido; relacionamento/link externo; aba ausente, extra ou
duplicada; linha física inválida; conteúdo compartilhado inválido; cancelamento; e
limites excedidos. Limites herdados do leitor seguro: 20 MiB comprimidos, 200 MiB
descomprimidos, 100.000 linhas com conteúdo e 32.000 caracteres por célula.
Diagnósticos contêm apenas códigos/localização estrutural, nunca texto de célula,
caminho local ou dados pessoais. Mesclagens são inventariadas e não propagadas para
células vazias. Esses comportamentos não significam que a conversão financeira já
esteja implementada; esta etapa só entrega dados estruturais locais.

### Interpretação assistida tipada

Interpretadores separados aceitam valores de célula apenas quando o preparador pede
um tipo e a representação é inequívoca:

- Datas numéricas exigem serial inteiro e sistema de datas do workbook conhecido;
  usa epoch 1900 ou 1904. Serial 60 no sistema 1900 é inválido; fração/horário,
  negativos e fora do intervalo são pendências. Datas textuais aceitas exatamente
  como `yyyy-MM-dd` ou `dd/MM/yyyy`; nenhuma conversão usa fuso.
- Dinheiro numérico usa decimal OpenXML com ponto decimal invariável; texto aceita
  somente gramática pt-BR sem símbolo, por exemplo `1.234,56`. Conversão a centavos
  exige até duas casas e não arredonda. Texto misto (`PAGO 10,00`), `10.00` textual,
  valor negativo, overflow ou formatação não suportada resulta em pendência.
- Em `CLIENTE`, sugestão de CPF/telefone exige rótulo explícito `CPF:`/`TEL:`,
  dígitos completos e validação (CPF por dígitos verificadores; telefone com DDD,
  10 ou 11 dígitos). Sem rótulo, inválido, duplicado conflitante ou sobra ambígua,
  conserva o texto integral e não atribui identificador. Qualquer sugestão válida
  ainda exige confirmação humana.
- PC e lacunas físicas podem separar grupos candidatos; sequência não é contrato
  confirmado. Reinício de PC, lacuna, sequência irregular ou PC ilegível exige revisão;
  nenhuma regra usa nome/CPF/data como chave ou mescla pessoas/contratos.
- Índice de estilo da célula e presença de formatação condicional são evidências
  estruturais, não cores financeiras normalizadas. Cor/estilo nunca cria pagamento,
  valor ou situação confirmados; variações de tema/tint permanecem ambíguas.

Diagnósticos de interpretação usam códigos (`data-original-ambigua`,
`valor-original-ambiguo`, `contato-rotulado-invalido` ou
`contato-rotulado-conflitante`) sem repetir os valores de entrada.
