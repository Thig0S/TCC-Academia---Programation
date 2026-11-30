# Matriz sintética de testes — `dados-planilha`

Esta matriz descreve somente fixtures fabricadas pelos testes. Nenhum teste abre,
referencia ou copia a planilha privada da loja. As identificações, datas, valores,
IDs e textos são fictícios; não servem como massa de apresentação ou estimativa da
carteira.

| Caso | Fixture/oráculo | Resultado esperado |
| --- | --- | --- |
| Quatro abas originais | `FixturePlanilhaOriginalSintetica` cria as quatro abas com cabeçalho e linhas sintéticas | Nomes e coordenadas preservados; leitura futura independente de dados reais |
| Várias entidades na linha | Linha 2 sintética tem venda/parcela/recebimento como entidades relacionadas | Uma origem física; três vínculos tipados; contagem física igual a 1 |
| Homônimo e reinício de PC | Cliente Sintético Repetido aparece em dois blocos; PC volta a 1 | Candidatos distintos; nunca fundir por nome/data ou numerar a linha duplicada como pagamento |
| Pagamento pendente | Situação colorida sintética sem montante comprovado | Não inferir valor recebido; contrato fica pendente ou excluído inteiro |
| Oráculo de seleção | `cand-sintetico-01` inclui linhas 2–3; candidatos 02/03 são excluídos inteiros | 1 venda, 2 parcelas, 1 recebimento, base 20.000 centavos, recebido datado 10.000, sem data 0, acréscimo 0 |
| Mesclagem/anotação | Fixture contém mesclagem vazia e conteúdo auxiliar sintético na coluna H | Inventariar estrutura/conteúdo sem propagar célula mesclada ou descartar auxiliar |
| Aba sem selecionados | Oráculo de resumo v2 mantém linha `Aba` com contagens e totais zero | Sete resumos presentes; somente o escopo daquela aba é zero |
| Nenhuma venda selecionada | Resumo global com quantidade de vendas zero | Não permitir abrir sessão de avaliação sem carteira |
| Compatibilidade v1 | XLSX sintético canônico existente em `PreviaPlanilhaImportacaoV1Tests` | Digest literal fixado em `927d5235af831ae2755d1c33e72cc2a1f788de26dc348fd2c8b6e72bcfb2f17e`; reempacotar/reordenar não o altera |
| Privacidade da fixture | Teste confere bytes/hash da fonte sintética e busca SQLite/DB no diretório temporário | Nenhum acesso à fonte real, escrita na fixture ou banco aberto/criado |
| Leitor estrutural original | `LeitorOriginalPlanilhaTests` usa somente XLSX fabricado e mutações temporárias | Quatro abas, cabeçalho repetido preservado, linha só formatada ignorada, auxiliar/merge inventariados; conteúdo inseguro e limites recusados com códigos sem canários/caminhos |
| Interpretação conservadora | `InterpretadorValorOriginalPlanilhaTests` usa valores fictícios | Seriais 1900/1904, serial 60, formatos exatos, sem arredondamento, CPF/TEL só rotulados e validados; estilo/cor não vira pagamento; agrupamentos sempre exigem confirmação |
| Preparação pela CLI | `Cli_PrepararOriginal...` inicia processo real com fixture sintética | Cópia/hash byte a byte, workbook/manifesto iniciais, status `Revisar`, sem saída de células no console, sem SQLite, colisões/caminhos inválidos recusados e temporários próprios removidos |
| Validação do trabalho | `ValidadorTrabalhoRevisaoPlanilhaTests` prepara e edita pacote sintético | Cobertura integral, coordenadas/referências, decisões uniformes por candidato, pendências em inclusão e falsa classificação não financeira recusadas; exclusão completa e auxiliar justificado são aceitos |
| Exportação v2 | `ExportadorSelecaoPlanilhaTests` e teste de processo usam 1 venda, 1 parcela e 1 recebimento sintéticos vinculados à mesma linha | Seleção parcial, 7 resumos (incluindo abas zeradas), contagem física 1 apesar de 3 vínculos, acréscimo 1.000 centavos, manifesto/digest verificáveis, estabilidade ao reempacotar e alteração do digest por mudança de valor/motivo/fonte |
| Leitura e prévia v2 | Exportação sintética volta pelo leitor/validador/canonicalizador v2; CLI gera modelo v2 | Mesma linha com 3 tipos de entidade, hash/digest financeiro e vínculos contra manifesto, entidade inventada e versão mista recusadas, abas vazias aceitas com contagem zero e comportamento v1 mantido |
| Migration/schema v2 | `VendasDbContextSchemaTests`, inicializador e backup com SQLite temporário | Lote/resumos/origens/mapeamentos v1 sobrevivem à migration; metadados v1 permanecem nulos, schema v2 armazena três vínculos na mesma coordenada, total de aba com zero, FKs/constraints recusam estado inválido e consulta SQL seleciona tabela de totais por versão |
| Aplicação v2 | `AplicarV2_GravaSnapshotManifestoOrigensEVinculosAtomicamenteEReconheceReplay` usa exportação/manifesto e SQLite local sintéticos | Lease e revisão divergente impedem escrita; cancelamento/falha intermediária revertem snapshot e lote; confirmação persiste metadados/origem física/vínculos/totais na transação; resposta perdida é recuperada por replay sem segunda escrita; manifesto divergente após confirmação não muta o banco |

Os testes futuros devem ampliar esta matriz sem usar dados reais. Resultados visuais,
logs, snapshots e traces devem conter apenas os identificadores sintéticos. Um teste
que só usa mocks pode injetar falhas, mas não prova persistência financeira; o E2E
conclusivo usa API e SQLite reais de teste.
