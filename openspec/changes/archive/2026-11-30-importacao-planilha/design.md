# Design

## Context

Motivação e capabilities em `proposal.md`; requisitos em PRD/RF-044–050/CA-079–087,
decisão central e roadmap em TDD/DEC-045/IMP-01–06. O apply está autorizado. Contrato,
parser/preflight, domínio legado, relatório, schema/migration, leitura/reidratação SQLite,
gravação comercial, lease do host, backup verificável, restauração offline do backend e unidade
backend de carga atômica, consulta durável, reconhecimento/replay e cenários transacionais de
conflito/falha/cancelamento/confirmação incerta já têm implementação e verificação sintética.
CLI dos sete comandos, runbook local offline e testes de processo sintéticos estão implementados.
O E2E integrado browser→API→SQLite de carga sintética, consulta, edição legada, baixa,
correção, resposta perdida e reinício também foi executado nos dois viewports previstos.
O original foi apenas inspecionado localmente, sem expor dados.

Existem domínio/aplicação/SQLite, parser/preflight XLSX, API local autenticada em loopback
e composição Angular demo/HTTP. A CLI agora liga modelo, validar, prévia, aplicar, consultar-lote,
backup e restaurar, com códigos de saída e confirmações explícitas definidos no TDD.
`AplicadorLoteImportacaoSqlite`
implementa a carga inicial no backend sem reutilizar o Save comercial: valida prévia e confirmação,
adquire lease, exige backup verificável equivalente ao destino, confere revisão/vazio numa
transação imediata, grava o conjunto financeiro e proveniência/mapeamentos/totais/lote, relê antes
do commit único e avança uma revisão. `ConsultorLoteImportacaoSqlite` recupera identidade e sete
resumos confirmados sem escrita; replay idempotente ocorre antes da exigência de banco vazio.
Saídas padrão não expõem caminhos, valores de células ou exceções; testes de processo verificam
confirmação por lote/digest/revisão/destino, replay, erro e estado indeterminado.
O domínio permite ausências apenas no caminho importado; SQLite mantém criação nativa completa
e a migration nova adiciona proveniência, nulls condicionados e tabelas de lote/origem. O gravador
comercial persiste snapshots completos em transação imediata e não toca nos metadados do lote.
A integração HTTP usa DTOs/validação wire estritos.

## Goals / Non-Goals

**Goals:**
- Introduzir reconstrução legada sem relaxar criação/recebimentos novos.
- Reutilizar domínio e infraestrutura existentes; manter importação administrativa offline.
- Unificar commit de dados/proveniência/lote e exigir recuperação verificável.
- Propagar nulabilidade e histórico sem data até UI, sem cálculos financeiros duplicados.

**Non-Goals:**
- Não automatizar limpeza, extração de contatos ou interpretação de cores do original.
- Não preencher/conferir planilha real nem executar a carga real neste desenvolvimento.
- Não criar uploads, endpoints de carga, sincronização, mesclagem incremental ou desktop.
- Não fornecer autenticação humana ou auditoria de autoria individual inexistente.

## Decisions

### 1. Formato padronizado e leitura sem Office

Adotar as seis abas de DEC-045/7: Lote, Vendas, Parcelas, Recebimentos, Alocacoes,
Origens. Texto explícito para IDs/CPF/telefone e datas ISO; centavos inteiros. Preparador
confere blocos/reinício PC e cobertura das quatro abas. Importador não prova que o mapa
manual contém todos os registros originais: exigir conferência humana documentada.
Reaparição entre abas requer decisão canônica explícita, sem deduplicação por nome.
Em `Origens`, `tipoRegistro` define a entidade incluída canonicamente; IDs relacionados
adicionais são referências e precisam resolver para a mesma venda. Resumos por aba
agrupam todas as finanças segundo a origem administrativa da venda; a linha canônica da
venda deve vir dessa aba. Status textual é conferido contra alocação e `dataReferencia`:
Paga requer liquidação integral; sem liquidação, vencimento anterior é Atrasada e
vencimento na referência ou posterior é Pendente.

Biblioteca implementada: DocumentFormat.OpenXml 3.5.1/MIT somente na Infraestrutura,
com asset net10.0; restore locked/build Release/auditoria transitiva registrados na
tarefa 1.1. Alternativas: COM exigiria Office; parsing de texto/cores inventaria regras;
biblioteca de mais alto nível aumentaria dependência sem necessidade. Gerar modelo
somente vazio ou sintético; fontes reais ficam ignoradas, nunca fixtures derivadas de
clientes reais.

O preflight/read-only implementado rejeita fórmulas, macros, criptografia, links externos,
mesclagens de dados, pacotes/XML inválidos e tipos fora do contrato. Aplica os limites
DEC-045/13: 20 MiB comprimidos, 200 MiB descomprimidos no total, 100 mil linhas com
conteúdo e 32 mil caracteres por célula, sem truncar; XML é lido com DTD proibido e
resolver externo nulo. Data serial Excel deve ser convertida/conferida na preparação,
não adivinhada no parser.

### 2. Fronteiras e estrutura

Propostos: `src/VendasEmAberto.Importador/` como console/composition root;
`Aplicacao/Funcionalidades/Importacao/` para validação/prévia/aplicação/consulta de lote;
`Infraestrutura/Importacao/` para XLSX e `Infraestrutura/Persistencia/Sqlite/` para
persistência de lote, migrations e recuperação. Portas ficam na Aplicacao, sem OpenXML
no domínio ou Angular. Reutilizar MediatR/FluentResults onde já são padrão, sem converter
falhas físicas em validação por mensagem.

Gramática, pré-condições, confirmações e códigos de saída do CLI implementado estão no
TDD/DEC-045/9. `validar`/`previa` não abrem nem criam banco. `aplicar` exige banco existente,
caminhos absolutos e confirmação explícita de loteId, digest SHA-256 e revisão esperada;
`restaurar` exige repetição do destino absoluto normalizado. Não há banco padrão em
LocalApplicationData. Diagnóstico padrão contém somente códigos, coordenadas e totais agregados;
não há opção de arquivo detalhado pessoal na CLI.

### 3. Proveniência e domínio legado

Preservar tipo de recebimento separado da proveniência: entrada importada continua
Entrada, demais históricos usam HistoricoImportado, todos com marca Importado; novos
pagamentos Individuais continuam Nativos mesmo em venda Importada. Somente essa marca
persistida, nunca um parâmetro do cadastro HTTP, habilita ausência de data/forma.
Venda Importada admite CPF/telefone null, mas qualquer valor conhecido é validado.

Reconstrução legada preserva bases/calendário e posições pagas comprovadas; nativa
continua usando factories atuais. Bases positivas, números 1..N, IDs únicos, soma das
bases, alocações integrais sem dupla liquidação e reconciliação continuam obrigatórios.
Recebido efetivo alocado deve ser >= base; excesso explícito vira acréscimo. Soma das
alocações efetivas é o valor do recebimento. `temEntrada=true` exige exatamente um
recebimento Entrada exclusivo da parcela 1 pela própria base, sem acréscimo; data conhecida
coincide com `dataVenda`. Datas-base são obrigatórias; data de recebimento conhecida é validada no intervalo
venda..referência; entrada datada coincide com a venda. Ausência nunca vira data da venda.

Leitor deve selecionar reconstrução adequada pela proveniência persistida e validar
também todos os recebimentos Nativos completos dentro de venda Importada. Nova baixa
e correção não podem aceitar null por a venda ser legada. Histórico importado é somente
leitura; nenhum botão ou handler de correção Individual pode alterá-lo.

O gravador SQLite reforça esses limites para qualquer snapshot recebido: vendas existentes
não podem trocar proveniência; recebimentos existentes não podem trocar proveniência/origem
nem identidade/alocações protegidas; novas baixas são apenas Individual/Nativo completas.
Venda nova importada é recusada pelo Save comercial, pois não teria mapeamento/lote atômicos.
Inserts incluem o enum de proveniência explicitamente e conflitos de identificador não
atualizam o tipo existente. Edição de cliente e status, baixa e correção não escrevem nas
tabelas de lote/totais/origens/mapeamentos; elas preservam IDs de origem e lote sem alterações.

Edição cadastral exige leitura da proveniência/estado atual para decidir se null é
manutenção autorizada ou remoção proibida. Separar validação estrutural do body da
validação do domínio após carga/revisão, sem preservar a antiga suposição de que toda
identificação pode ser validada antes de conhecer a venda. Manter conflito antes de
no-op, rascunho e gravação única; não apagar contato conhecido.

### 4. Digest, lote e atomicidade

Canonicalizar versão, referência, IDs de origem, dados, ordens, classificações, mapa de
origens e totais declarados numa representação UTF-8 determinística, com null distinto
de vazio e ordenação por chave/ordem explícita. Digest SHA-256 representa conteúdo
semântico, não timestamps/ZIP do XLSX. Prévia informa digest/lote/destino/revisão;
aplicar relê/valida e exige os confirmados. Mudança de conteúdo invalida a prévia.
Implementar a serialização com `Utf8JsonWriter`, ordem de colunas do contrato e desempate
ordinal pelos demais campos; ignorar apenas o índice físico de linha do XLSX padronizado,
que não é dado financeiro. A prévia é snapshot de coleções defensivas, separa erros de
avisos e lembra que a cobertura contra a planilha original depende de conferência humana.

API e ferramentas que abrem ou alteram o banco compartilham lease de processo por caminho normalizado.
Implementado para o host e a carga inicial: arquivo lateral estável, derivado de `Path.GetFullPath`,
aberto com `FileShare.None`, adquirido antes de preparar/migrar o SQLite e mantido até
`ApplicationStopped`; o aplicador de lote adquire antes de verificar backup e abrir o destino.
O comando `backup` adquire o lease da origem; o futuro comando de restauração também deve fazê-lo.
O comando CLI `restaurar` também chama o restaurador backend sob o mesmo lease. O lease não
substitui locks SQLite nem protege contra programas externos que ignorem o protocolo: o runbook
exige encerrá-los e operações recusam locks OS/SQLite. Validar/prévia não adquirem lease mutável.

Sequência implementada para a carga inicial: validar candidato/totais em memória → lease →
reconhecer registro durável do mesmo lote antes de backup/destino vazio → verificar backup e schema
para lote novo → transação imediata → conferir lote/revisão/vazio e equivalência do backup com o
destino sob a transação → gravar conjunto e proveniência/mapeamento de IDs/lote → reler snapshot e
commit único. O registro é consultado novamente dentro da transação para fechar corrida cooperativa.
O aplicador usa a mesma conexão/transação para todos os inserts; não chama o Save comercial nem
aplica migrations. A tarefa 5.3 comprova revisão obsoleta e concorrência sob lease, rollback de
falha/cancelamento depois de inserts reais e confirmação indeterminada com consulta posterior;
os limites da injeção de falhas estão registrados abaixo.

Schema de importação (tarefa 3.1): `LotesImportacao` guarda loteId, digest, formato,
referência, identificador da versão de origem e revisão confirmada; `TotaisLoteImportacao`
guarda os sete escopos da planilha, suas quantidades/totais e linhas conferidas por aba;
`OrigensImportacao` guarda cada coordenada física revisada e suas decisões/referências;
`MapeamentosOrigem` associa IDs financeiros canônicos de origem aos IDs internos tipados.
IDs de origem são únicos dentro do lote; coordenadas são únicas por lote. FKs para o lote
e para o identificador interno são restritivas, sem cascade. Origens não duplicam dados
pessoais de venda.

Migration adiciona proveniência Nativa/Nativo com default 0 para as linhas anteriores,
sem classificá-las como importadas. CPF/telefone e data/forma tornam-se nullable com
CHECKs condicionais: contato null só em venda importada; data/forma null só em
recebimento importado Entrada/HistoricoImportado. O CHECK de origem inclui
HistoricoImportado; os checks de valores, status, ordem, chaves, FKs e IDs continuam
ativos. Não se criam registros de lote para vendas nativas existentes. Até existir backup
real conferido, a nova versão não deve ser iniciada contra banco operacional: exigir parada
dos consumidores e backup consistente verificado por versão compatível; a CLI `backup` agora
preserva schema conhecido sem migrar, mas nenhum banco real foi aberto ou copiado nesta Change.
Cópia simples com WAL ativo não satisfaz o requisito. O downgrade é recusado para não converter nulls
em sentinelas, descartar proveniência ou remover registros de lote; retorno exige
restauração explícita de backup verificado.

Quando o histórico contém apenas um prefixo de migrations conhecidas, a inspeção compara
colunas, checks, índices e FKs físicos com o `TargetModel` da última migration aplicada
antes de autorizar o upgrade. Com todas as migrations aplicadas, compara com o modelo EF
vigente. O leitor escolhe `Reconstruir` ou `ReconstruirLegado` pela proveniência da venda
e confere que a proveniência de cada recebimento reconstruído coincide com a persistida;
nulls, enums e combinações não autorizadas resultam em dados persistidos inválidos.
Replay e consulta de 5.2 implementados: mesmo lote+digest confirmado retorna `JaAplicado` com a
revisão original e sem qualquer escrita, mesmo com pagamentos posteriores e backup antigo; mesmo
loteId com digest alterado e outro lote em base com lote confirmado retornam `ConflitoLote`. Base
nativa populada sem lote mantém `DestinoNaoVazio`. A consulta usa lease e transação de leitura e
retorna metadados duráveis e sete totais, sem recalcular ou alterar o estado. Testes sintéticos
verificam digest estável após reempacotar/reordenar, replay pós-pagamento/revisão, conflitos e
consulta ausente. Na tarefa 5.3, SQLite real confirma preservação em revisão obsoleta, rollback
após falha/cancelamento depois de gravações e um único vencedor entre aplicadores concorrentes.
Um seam interno executa commit real antes de simular resposta perdida; resultado é
`ConfirmacaoIndeterminada` e consulta lê o lote/digest/revisão/sete totais confirmados sem retry.
O seam não simula pane de energia/processo, fsync/dispositivo ou falha nativa do SQLite durante
o commit; operações externas que ignorem lease não fazem parte da prova.

### 5. Schema e recuperação

Migration nova, sem editar Inicial. Adicionar proveniência e nulls condicionados por
CHECKs/validação de reidratação, preservar nativos e constraints de IDs/ordens/FKs.
Atualizar inspeção de schema, leitor e escritor SQL explícitos, não só o EF model.
Registro do lote deve sobreviver aos Saves comerciais que atualizam snapshots.

Backup consistente via BackupDatabase, sem cópia ingênua do arquivo com WAL. API atual
aplica migrations em startup: runbook exige backup compatível antes da atualização e
primeira execução nova. A CLI de backup aceita schema antigo sem migrar e verifica
integridade/FKs/schema/revisão/reabertura/igualdade de objetos e linhas.

`RestauradorBancoSqlite` implementa restore sob lease offline, somente sobre destino
existente e compatível, após confirmação explícita. Cria e confere candidato e salvaguarda
com `BackupDatabase` no mesmo volume; preserva o nome identificável da salvaguarda após
sucesso/falha, tenta checkpoint/retorno de WAL e recusa locks/auxiliares remanescentes
sem removê-los. A publicação usa `File.Replace` e o backup fonte nunca é consumido.
Testes sintéticos exercitam identidade/lote/revisão, WAL/SHM ativo, destino incompatível,
lease, falha antes da substituição e resposta perdida depois dela. CLI e teste de processo
confirmam recusa sem repetir o destino e restauração com salvaguarda verificável; nenhuma
restauração operacional foi feita.

### 6. API, UI e relatórios

Evolução local coordenada e **BREAKING** de DTOs/respostas `/api/v1`, não uma API cloud.
Proveniências, origem HistoricoImportado e nulls passam explicitamente pelos mappers
C#/TS; contratos antigos não são prometidos para esses novos registros. Cadastro e
baixa/correção nativos mantêm obrigatórios e não aceitam ativar exceção por flag.
Loopback, Bearer técnico, proxy, Fetch Metadata, no-store e ausência de CORS mantidos.

Data conhecida/forma desconhecida continua no período da data. Sem data sai de
indicador mensal/intervalo/série, mas integra pago/saldo e impede a regra de contrato
sem recebimentos no total de Prejuízo. Relatório adiciona recebimentosSemData e
totalRecebidoSemDataCentavos, todos os status/todo histórico, sem variação pelo mês.
Preservar seletor, série, cartões e detalhes já implementados, sem reverter UI a
descrições históricas de capabilities que ainda mencionam dashboard futuro.

UI: desconhecidos textuais, busca null-safe, Paga com data desconhecida distinta de
pendente, histórico imutável, formulários cadastrais com manutenção/complemento de
ausências. Configurações distingue base local e demo sem afirmar aprovação operacional.
Adaptador demonstrativo fornece proveniência nativa e seção sem data vazia; seed e
estado efêmero mantidos, sem dados reais no browser storage ou evidências de teste.

### 7. Verificação integrada no browser

O fixture E2E gera uma planilha XLSX determinística somente em diretório temporário usando
o gerador de teste .NET; a CLI calcula prévia, cria backup do SQLite temporário vazio,
aplica e consulta o lote antes de reiniciar a API no mesmo banco. O browser consulta a venda
importada, edita somente o cliente sem preencher CPF ausente, paga a primeira parcela
pendente, intercepta e descarta a resposta HTTP após confirmar que a API respondeu 200,
consulta o detalhe pelo fluxo explícito de incerteza e reconhece a conferência sem duplicar
recebimentos. Em seguida corrige apenas o recebimento individual nativo, recarrega e reinicia
a API, comparando IDs, revisão, proveniência e valores antes/depois. Um afterEach remove os
arquivos SQLite temporários e reabre um banco vazio para impedir contaminação entre testes.

O gate do proxy conserva origem loopback estrita e default 4200; `VendasLocal__PortaInterface`
permite configurar outro número de porta somente para alinhar o listener local e E2E, sem
wildcard ou mudança do alvo/endereço da API (decisão registrada no TDD, seção 9).
Chromium executa em 1366×768 e 390×844, nos dois temas, com ações por teclado e verificações
de roles/labels/foco. As verificações de contraste de texto selecionado exigem pelo menos
4,5:1. Reflow sem overflow de documento é conferido também a 683 px e 320 px, larguras
equivalentes/restritivas para zoom de 200%/400% sobre viewport desktop; isso não substitui
zoom nativo do navegador. Capturas sintéticas são anexadas ao relatório Playwright local e
ficam sob `frontend/test-results/local/`, ignorado pelo Git. A automação não executa leitor
de tela/tecnologia assistiva real e não certifica acessibilidade integral.

## Risks / Trade-offs

- [Preparação humana trabalhosa] → modelo vazio, instruções, IDs explícitos e prévia;
  não prometer limpeza automática do original ou completude provada pelo parser.
- [Histórico sem data muda relatórios] → separar total não mensal e testar reconciliação
  em todos os status, inclusive entrada e transições administrativas.
- [Nulabilidade atravessa todo o sistema] → release coordenado domínio/schema/API/UI;
  fixtures nativas e legadas, sem casts/defaults que ocultem incompatibilidade.
- [Migrations SQLite fazem rebuild] → backup anterior, testes com schema Inicial real,
  inspeção atualizada e restauração testada; não recriar banco para contornar falha.
- [Lote confirmado depois modificado por comandos] → registro durável independente do
  snapshot atual, preservado pelo gravador comercial e reconhecimento sem rollback.
- [Dados pessoais em diagnóstico] → arquivos privados ignorados, saída mínima e testes
  com marcadores sintéticos em logs/traces; ignore não substitui acesso/backup protegidos.
- [API ativa durante restauração] → lease cooperativo + locks + operação offline; não
  alegar proteção contra edição externa maliciosa dos arquivos pelo mesmo usuário.

## Migration Plan

1. Após revisão e novo apply, executar IMP-01–06 de DEC-045 com testes sintéticos por
   funcionalidade e commits próprios na mesma branch; nenhum acesso a base operacional.
2. Antes de migrar cópias existentes, criar/verificar backup em schema antigo. Testar
   migration para o novo schema sem mudar registros/revisão; recusar futuro/alheio.
3. Provar carga sintética vazia, reabertura/reinício, replay, conflito, commit incerto,
   novos comandos e restauração. Não efetuar rollback de schema por downgrade implícito;
   versão anterior exige restauração deliberada de backup anterior compatível.
4. Publicar documentação de modelo/comandos, limitações e verificações reais realizadas;
   revisar matriz de specs/CA, validar OpenSpec e privacidade. Só ao concluir escopo
   autorizado: sincronizar/arquivar, conferir resultado e abrir um único PR pelo template.
5. Cópia real preenchida, responsável pela conferência, destino real e autorização de
   carga são etapa posterior separada. Não são bloqueios para desenvolvimento sintético
   nem requisitos para arquivar esta Change de ferramenta quando completamente entregue.

Sem questões materiais de produto abertas para implementar com fixtures. Casos reais
inconsistentes bloqueiam sua carga e exigem nova decisão, nunca ajuste heurístico do parser.
