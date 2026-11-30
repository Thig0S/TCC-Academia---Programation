# Design

## Context

Ver `proposal.md` para motivação e PRD/FON-051/RF-051–055/CA-088–094 e TDD/DEC-046
para decisões confirmadas. Fonte real não foi aberta nesta proposta; o inventário
documental de `docs/planilha-loja/README.md` registra quatro abas, A:G, mesclagens,
cabeçalhos repetidos e conteúdo auxiliar. Não é validação financeira da fonte.

Pontos de integração observados:

- `backend/src/VendasEmAberto.Importador/ExecutorImportador.cs`: sete comandos locais,
  saída segura, códigos 0–5, sem conversor do original.
- `Infraestrutura/Importacao/ContratoPlanilhaImportacaoV1.cs` e
  `ValidadorSemanticoPlanilhaImportacaoV1.cs`: coordenada única em `Origens`, uma
  inclusão canônica por entidade, rejeição de origem duplicada (linhas 588–591).
- `Persistencia/Sqlite/Configuracoes/OrigemImportacaoConfiguracao.cs`: chave física
  `(LoteId, AbaOriginal, LinhaOriginal)`; não comporta múltiplos registros de entidade
  na mesma linha. Não é apenas mudança no gerador de planilhas.
- Aplicador, lease, backup, restaurador e inspetor de schema já existem.
- `backend/Run-LocalApi.ps1` e fonte HTTP Angular já integram stack em loopback;
  `frontend/e2e/importacao-legada.local.spec.ts` já verifica lote sintético v1.

## Goals / Non-Goals

**Goals:** tornar preparação rastreável, revisão explícita e avaliação isolada;
reusar regras de domínio/CLI/stack; separar v1 de v2 e proposta de fato aprovado.

**Non-Goals:** interpretar qualquer Excel, resolver ambiguidades automaticamente,
mesclar carteiras, substituir a operação, anexar dados privados ao Git, usar v2 para
relaxar cadastro/baixas nativas, implementar autenticação humana ou avaliação pública.

## Decisions

### 1. Pipeline separado, sem duplicar o motor financeiro

Usar o console existente e componentes novos em `Infraestrutura/Importacao`, com
modelos de trabalho sem acesso a SQLite. Sem biblioteca nova obrigatória: OpenXML
já está presente. Não usar Excel instalado, macro, upload ou processamento remoto.

```text
Copia privada --> preparar-original --> trabalho revisavel + manifesto
                                            |
                                     revisao solicitante
                                            |
                                     exportar-selecao
                                            |
                         v2 + manifesto fechado + identidades
                                            |
                                validar/previa + equipe aprova
                                            |
                      gate posterior --> aplicar offline em SQLite novo
                                            |
                                  stack local de avaliacao
```

Gramática proposta (caminhos absolutos, sempre destinos novos):

- `preparar-original <origem.xlsx> <diretorio-novo> <referencia-ISO>`: cria pacote
  de trabalho sem banco. Referência é informada, não inferida de cores ou arquivo.
- `exportar-selecao <diretorio-trabalho> <diretorio-novo>`: verifica versão-fonte,
  decisões completas e invariantes; exporta v2 e manifesto fechado, não aplica.
- `modelo <destino.xlsx> --versao 2`: modelo v2; `modelo <destino.xlsx>` permanece v1.
- `validar`, `previa`, `aplicar` e `consultar-lote` despacham explicitamente por versão;
  backup/restaurar continuam com a gramática existente. Aplicação v2 recebe também
  `--manifesto <manifesto.json>` para verificar sua identidade contra o lote.

Códigos novos preservam convenções: 0 pacote produzido (não aprovação); 2 entrada,
revisão ou contrato inválido; 3 colisão/conflito; 4 indisponível/cancelado. Código 5
permanece resultado indeterminado de commit, nunca erro banal de conversão. Diretório
temporário exclusivo é publicado como pacote só ao concluir; não sobrescrever saída.

### 2. Pacote de trabalho versionado e privado

Pacote proposto `trabalho-v1`:

- `fonte.xlsx`: cópia byte a byte somente leitura, com SHA-256 verificado; original
  nunca aberto em escrita. Modificar a cópia exige novo pacote e revisão.
- `trabalho.xlsx`: abas `Controle`, `Candidatos`, `Vendas`, `Parcelas`, `Recebimentos`,
  `Alocacoes`, `Linhas`, `Vinculos`. Abas financeiras seguem campos do modelo, mas
  permitem faltas enquanto rascunho; isso nunca é confundido com lote importável.
- `manifesto.json`: identidade/versão da fonte, inventário de linhas, propostas,
  pendências e versão do algoritmo. A revisão autoritativa é `trabalho.xlsx`;
  exportação reconstrói manifesto fechado, não confia em edição paralela do JSON.

`Controle`: versão do trabalho, hash-fonte, referência de conferência, identificador
opaco do pacote. `Candidatos`: candidatoId, decisão (`Revisar`, `Incluir`, `Excluir`),
motivoCodigo e vendaOrigemId. `Linhas`: aba/linha física, classificação, candidatoId
quando conhecido e motivo; linhas sem candidato exigem decisão de exclusão ou
classificação conferida. `Vinculos`: coordenada e entidade tipada, papel canônico ou
duplicata. Entidades/IDs criados na revisão também precisam de fonte física real.

Preparador sugere IDs opacos por pacote/coordenada/tipo/índice, nunca por nome/CPF.
Nome/data/PC ajudam só a propor agrupamentos; revisão confirma fronteiras. Nomes,
contatos e texto-fonte ficam apenas nos arquivos privados e não em console/testes.
Salvar células de texto como texto OpenXML, nunca fórmula; recusar fórmulas mesmo
no arquivo de trabalho. Não produzir CSV para evitar interpretação de fórmulas.

### 3. Leitura conservadora do original

Adaptador específico às quatro abas/cabeçalhos documentados, não leitor universal.
Inventariar toda linha com conteúdo, inclusive além de A:G; vazios com formatação não
contam. Cabeçalhos repetidos/mesclagens/auxiliares são propostas de classificação,
nunca descartados silenciosamente. Não preencher valores de células mescladas nem
propagar data/nome de linha anterior como fato confirmado.

Datas: ler sistema 1900/1904; serial integral em intervalo válido, rejeitando serial
60 do sistema 1900; strings ISO ou dd/MM/yyyy exatas. Hora/fração ou texto ambíguo
vira pendência. Valores: decimal para centavos exatos; string numérica somente com
gramática pt-BR inequívoca; sem arredondamento, texto misto não vira primeiro número.
Contato em texto CLIENTE só gera sugestão separada quando explicitamente rotulado
`CPF:`/`TEL:` e completo/validado, sempre sujeita a confirmação; conflito, texto sem
rótulo ou sobra ambígua permanece integral como pendência, sem atribuição.

Verde/vermelho/branco são evidências registradas, não prova de valor recebido. Não
interpretar automaticamente temas/tints/formatação condicional não suportados como
situação; registrar ambiguidade. Valor recebido é preenchido/conferido explicitamente.
RN-027–031 continuam; ausência de CPF/telefone e data/forma histórica tem exceções
restritas já implementadas, sem tornar data da venda/vencimento ou valor opcionais.

Reutilizar proteção ZIP/XML (20 MiB comprimidos, 200 MiB descomprimidos, 100 mil
linhas, 32 mil caracteres/célula, DTD/resolução externa proibidos), separando política
de mesclagem: original inventaria; formato padronizado/trabalho não admite mesclagem
em dados. Fórmulas/macros/links externos/criptografia são recusados nos dois caminhos.

### 4. Seleção por contrato e manifesto fechado

Exportação exige decisão para cada candidato e classificação de cada linha; nenhum
`Revisar` pode virar inclusão silenciosa. `Excluir` pode conservar pendência financeira
sem resolução, com motivo. Se fronteiras de dois candidatos forem ambíguas, excluir
o grupo inteiro ou resolver antes de incluir; não selecionar metade duvidosa.

Validar dependências completas por venda. Um erro em incluído bloqueia exportação;
não remover entidades inválidas automaticamente. Só marcar `NaoFinanceira` por
decisão específica, não como atalho para registro excluído.

Manifesto fechado versionado inclui hash-fonte, referência, decisões/justificativas,
mapa completo de coordenadas/candidatos, incluídos, excluídos/pendentes e duplicatas,
contagens por aba e totais conhecidos. O digest canônico usa dados tipados e ordenação
estável; não inclui caminho local/horário de geração/metadados ZIP. Alterar seleção,
motivo, fonte ou valor altera identidade. Arquivo contém dados privados quando
necessário à conferência; não é enviado à API/browser.

Os sete resumos do lote incluem só contratos selecionados. Saldo conferido é derivado
do domínio (base pendente), não total-base menos recebido quando há acréscimo. Não
calcular total da carteira completa com valores desconhecidos dos excluídos.
Prévia imprime contagens e códigos; evidencia seleção parcial, não nomes/contatos.
Equipe aprova hash da fonte + digest do manifesto + digest do lote e sete resumos em
registro local separado; `exportar-selecao` não falsifica assinatura/aceite.

### 5. Formato v2 e persistência compatível

Manter tipos financeiros, classificação das abas e sete linhas de resumo v1.
Mudanças propostas de contrato exato:

- `Lote`: colunas v1 mais `finalidade` (`Avaliacao`), `escopoSelecao` (`Parcial` ou
  `Integral`), `hashFonteSha256`, `digestManifestoSha256`; versão textual `2`.
  No v2, `linhasOriginaisConferidas` de cada aba admite zero e conta as coordenadas
  presentes em `Origens` desse lote; cobertura completa e exclusões ficam no manifesto.
  Os quatro resumos por aba permanecem obrigatórios mesmo com seleção vazia numa aba.
- `Origens`: `abaOriginal`, `linhaOriginal`, `decisao` (`Incluir`,
  `DuplicataConferida`, `NaoFinanceira`), `justificativaCodigo`. Uma coordenada física
  por linha; exclusões financeiras estão no manifesto, não sob `NaoFinanceira`.
- `VinculosOrigens`: `abaOriginal`, `linhaOriginal`, `tipoRegistro`
  (`Venda`, `Parcela`, `Recebimento`), `entidadeOrigemId`, `papel` (`Canonica`,
  `Relacionada`, `Duplicata`), `abaCanonica`, `linhaCanonica`.
- `Vendas`, `Parcelas`, `Recebimentos`, `Alocacoes`: campos financeiros v1 inalterados.

Unicidade de vínculo por `(aba, linha, tipo, entidade, papel)`; exatamente uma
`Canonica` por entidade incluída. `Relacionada`/`Duplicata` exigem canônica existente
do mesmo tipo/ID; alvo duplicata é identificado por coordenada+tipo+entidade. Não
conflitar venda/parcela/recebimento da mesma linha. Venda canônica mantém aba
administrativa conferida; entidades relacionadas apontam à mesma venda. Contagem de
origens é por coordenadas distintas, nunca número de vínculos. Referências do
manifesto ao lote selecionado são validadas, sem declarar que o parser comprova fatos.

Adicionar tabelas físicas/vínculos v2, mantendo `OrigensImportacao` v1 intocada e
adicionando metadados versionados em `LotesImportacao` (defaults v1 sem inventar
manifesto). FKs compostas e constraints preservam integridade. Atualizar snapshot e
inspetor; nenhuma edição em migrations anteriores. V1 mantém canonicalizador e
digest exatos; normalizar finanças para aplicação comum somente depois da validação
específica da versão. V2 inclui vínculos e identidade do manifesto no digest.

Prévia v2 não acessa SQLite. Aplicação exige manifesto correspondente, prévia,
revisão, backup equivalente, lease e banco vazio; todas as finanças e metadados v2 na
mesma transação. Replay/indeterminação continuam pelo registro durável. Leitura e
escritas comerciais preservam proveniência sem reabrir arquivo de origem. Backup e
restauração comparam também novas tabelas; nenhuma migration automática via converter.

### 6. Sessão explicitamente isolada na stack existente

Responsabilidades confirmadas na revisão:

```text
Consulta:  Angular --> proxy local --> API --> SQLite isolado
Resposta:  Angular <-- proxy local <-- API <-- SQLite isolado
Comando:   Angular --> proxy local --> backend valida --> commit no SQLite
Sucesso:   Angular <-- resposta confirmada do backend <-- commit concluido
```

Frontend usa a fonte HTTP, não uma carteira codificada em TypeScript/JSON/assets,
seed ou bundle. Backend continua responsável por regras financeiras, validação e
persistência; não introduzir adaptador em memória para a sessão de avaliação.
Dados da carteira chegam ao browser pela API; não prometer invisibilidade dos dados
exibidos às ferramentas do navegador. Demo pública sintética continua separada.

“Descartável” descreve o caráter não operacional das simulações, não sua durabilidade:
pagamentos/edições confirmados são gravações reais no SQLite isolado. Reload e
reinício consultam o mesmo banco e conservam essas gravações; escolher outra base
vazia é uma ação explícita para recomeçar, sem apagar/restaurar a anterior. Falha da
API não ativa dados fixos nem anuncia sucesso local; perda de resposta mantém o
protocolo existente de resultado incerto.

Propor `Run-LocalApi.ps1 -StartFrontend -Evaluation -DatabasePath <absoluto>`.
Flag exige argumento de destino, não apenas variável herdada nem destino padrão;
backend recebe sinal de avaliação temporário restaurado no `finally`. Antes de
habilitar sessão, host confere lote v2/finalidade e escopo no banco; v1 sem metadados
nunca é promovido a avaliação implicitamente. Não impede tecnicamente alguém de
escolher arquivo errado: runbook exige verificação humana do destino e lote.

Endpoint autenticado aditivo `GET /api/v1/sessao`: modo `Local` ou `Avaliacao`,
avaliação com loteId opaco/escopo; modo comum sem manifesto/dados de seleção. Não
retorna caminho/hash de arquivo privado/nomes/contatos; `no-store`, Bearer, proxy/gate
existentes. Não altera corpos financeiros atuais. UI local carrega contexto antes
de habilitar comandos; erro não vira modo comum nem fonte demo. Demo não consulta
endpoint. Metadados/mappers estritos e testes de contrato acompanham a mudança.

Aviso persistente e acessível: `Avaliação privada — alterações são simulações`;
quando parcial, `Seleção parcial da carteira`. Identidade de lote na configuração
local e aviso nas confirmações. Não criar tela de upload/revisão web nem bloquear
simulações aprovadas. Reload mantém dia civil de nova sessão como hoje; não mudar
vencimentos para reduzir atrasos. Criar outra base nunca apaga a anterior.

O E2E conclusivo deve confirmar edição/pagamento por API e SQLite reais de teste,
conferir dados pelo backend após reload e reinício e comparar IDs/valores/revisão.
Interceptações servem à injeção de falhas, não a respostas de sucesso financeiro
falsas. Auditar fontes/assets/build com canários sintéticos e revisar arquivos
rastreados; não usar a carteira real para executar testes ou verificar o bundle.

## Risks / Trade-offs

- [Reconhecimento assistido agrupa cliente errado] → revisão por contrato, pendência
  explícita, origem e ausência de fusão automática; excluir grupo ambíguo.
- [Amostra parcial parece toda a carteira] → aviso persistente, manifesto e totais
  separados; cobertura não prova representatividade nem aceite financeiro.
- [Valores privados vazam em diagnóstico/captura] → arquivos fora do Git, console
  seguro, canários sintéticos e testes de não exposição; nenhuma execução real em CI.
- [v2 quebra replay/backup] → testes com banco v1 pré-migration, digests de referência,
  migration nova e comparação integral das tabelas novas/restauradas.
- [Mudança de referência altera atraso] → separar referência da conferência e dia de
  abertura; preservar datas e explicar discrepância em vez de ajustar histórico.
- [Aprovação do arquivo é tomada por aceite da interface] → registros separados de
  aprovação da seleção, confirmação técnica de carga e avaliação humana.

## Migration Plan

Implementar por DAD-01–06 (TDD/DEC-046), com commits por funcionalidade e testes
sintéticos. Antes de atualizar schema existente, parar consumidores e verificar
backup; exercitar isso em fixtures. Entregar um PR único só ao concluir tarefas e
verificações autorizadas, sincronizar/arquivar então; não abrir PR só de planejamento.
Rollback de versão com schema novo exige restauração offline verificada, não downgrade
destrutivo. Carteira real não é usada para testar rollback.

Gate privado posterior, fora das tarefas de apply técnico: autorização de preparação
da cópia/diretório restrito → revisão solicitante → aprovação da equipe vinculada às
identidades → autorização de carga no SQLite explícito → CLI offline/consulta de lote
→ stack de avaliação → roteiro com simulações → registro privado de resultados.
Pendências aceitas permanecem excluídas; lote novo usa base vazia nova. Retenção e
remoção de arquivos privados são decididas pelo responsável, nunca limpeza automática.

## Open Questions

Somente detalhes operacionais diferíveis: representante da equipe que aprovará,
diretório privado, versão/corte da cópia, referência de conferência e data da sessão.
Devem ser confirmados antes do gate privado; não impedem desenvolvimento sintético
nem autorizam leitura/carga real por omissão. Nenhuma decisão de arquitetura foi
deixada para inferência durante apply.
