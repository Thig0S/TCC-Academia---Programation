# Planilha de vendas da loja

## Atualização de planejamento — 30/11/2026

As pendências e hipóteses do inventário de 25/11 abaixo são históricas; as decisões
atuais estão em PRD/FON-049/050, RF-044–050, RN-027–031, CA-079–087,
TDD/DEC-045 e `openspec/changes/importacao-planilha/`. Contrato/modelo, leitor estrutural,
preflight, validador semântico, prévia/digest em memória, reconstrução legada, migration
SQLite, leitura/gravação com proveniência, lote atômico, consulta/replay e recuperação
offline passaram em verificações sintéticas. A CLI local liga `modelo`, `validar`, `previa`,
`aplicar`, `consultar-lote`, `backup` e `restaurar`; a seção abaixo é o runbook de preparação
e execução offline. A UI e integração browser→API continuam em andamento. Nenhuma planilha
real foi carregada; não houve backup/restauração operacional nem autorização de uso real.

Na Change `dados-planilha`, leitor estrutural, interpretadores tipados e comando
`preparar-original` foram exercitados somente com XLSX/valores sintéticos: inventário,
cópia/hash, pacote privado revisável, datas, valores e sugestões para revisão. Não
alteram a fonte nem confirmam finanças; pacote inicial não abre SQLite nem aprova
seleção. A validação estrutural do trabalho confere cobertura da cópia, decisões dos
candidatos e vínculos, sem representar aprovação da equipe. Não houve leitura nem
preparação do arquivo real. Regras de segurança, interpretação e formatos recusados estão em
[formato-importacao-v2-conversao.md](formato-importacao-v2-conversao.md#leitura-estrutural-do-original).

- O original foi disponibilizado novamente e inspecionado em modo somente leitura.
  `.gitignore` agora protege os formatos de planilha desta pasta; o XLSX não está rastreado.
- CLIENTE pode conter nome, CPF e telefone juntos; a cópia padronizada deve separá-los.
  CPF/telefone realmente desconhecidos serão permitidos somente em contratos legados.
- PC numera parcelas; entrada é PC 1; VALOR é base por parcela e o total é sua soma.
  Bloco e reinício de PC orientam contratos; reaparições/duplicidades exigem conferência.
- As quatro abas entram na preparação. CONTROLE POR FORA → Ativo; ambas de prejuízos
  → Prejuízo; JÁ ENCERRADOS → Ativo quitado comprovado, não Inativo. Excluídas da
  planilha não são reconstruídas; Inativas continuam sendo exclusão lógica na aplicação.
- Verde indica pago; vermelho atraso; branco/sem cor pendente. Cor não comprova
  valor/data/forma; cópia padronizada explicita a situação por texto conferido.
- Pagamentos importados exigem valor conhecido, mas podem ter data/forma desconhecidas.
  Sem data contribuem ao pago/saldo, nunca ao mês, e têm seção/total próprios.
- A CLI gera o modelo vazio, valida e exibe prévia; recusa pacotes inválidos, fórmulas,
  macros, links externos, criptografia e mesclagens, com limites de 20/200 MiB, 100 mil
  linhas com conteúdo e 32 mil caracteres por célula. Também aplica/consulta lotes, cria
  backups verificados e restaura offline com salvaguarda. O importador não interpreta nem
  altera o XLSX original. Preparação preenchida, conferência e qualquer carga real continuam
  dependendo de autorização própria.
- O contrato exato do modelo padronizado está em
  [formato-importacao-v1.md](formato-importacao-v1.md); o gerador cria somente cabeçalhos.

## Runbook local — preparação, backup, importação e restauração offline

A CLI não inicia a API nem chama endpoints. Para qualquer migração de uma base existente,
primeiro pare a API/consumidores e crie um backup verificado com uma versão compatível da
ferramenta; só depois inicie o host que aplica migrations no startup. Não use a carga de
planilha para mesclar uma carteira a uma base populada: `aplicar` aceita exclusivamente a
primeira carga em banco vazio preparado.

### 1. Preparar um banco novo e vazio

Escolha um caminho explícito e novo para o SQLite; crie previamente a pasta. O exemplo abaixo
é para PowerShell e serve somente a uma instalação local autorizada. Um caminho já existente
não é banco novo. Na primeira inicialização, a API aplica as migrations conhecidas, cria o
schema vazio e permanece ligada somente em loopback; pare-a com `Ctrl+C` antes das operações
CLI seguintes. Gere um segredo local efêmero conforme o contrato de configuração:

```powershell
$diretorio = 'C:\dados-locais'
New-Item -ItemType Directory -Force -Path $diretorio | Out-Null
$env:Backend__CaminhoBanco = Join-Path $diretorio 'vendas.sqlite'
if (Test-Path $env:Backend__CaminhoBanco) { throw 'Escolha um arquivo novo; não sobrescreva um banco.' }
$bytes = New-Object byte[] 32
$gerador = [System.Security.Cryptography.RandomNumberGenerator]::Create()
try {
  $gerador.GetBytes($bytes)
  $env:Backend__SegredoLocal = [Convert]::ToBase64String($bytes)
} finally {
  $gerador.Dispose()
  [Array]::Clear($bytes, 0, $bytes.Length)
}
$env:Backend__Porta = '5070'
dotnet run --project backend/src/VendasEmAberto.Api
```

O host mantém um lease enquanto estiver ativo. Confirme que ele encerrou e liberou o banco;
não tente executar backup, aplicação ou restauração com a API aberta. Remova as variáveis
temporárias ao terminar a sessão (`$env:Backend__CaminhoBanco = $null`,
`$env:Backend__SegredoLocal = $null` e `$env:Backend__Porta = $null`). Não passe um segredo
real em argumentos, arquivos versionados ou logs. Para um arquivo vazio já preparado pela
versão atual, não reinicie a API apenas para preparar de novo.

### 2. Backup antes de startup que possa migrar

Para uma base existente que será aberta por uma versão com migrations pendentes, pare todos
os consumidores e, **antes** do startup dessa versão, rode o comando abaixo com caminhos
absolutos distintos e um destino ainda inexistente em pasta existente:

```powershell
$projetoImportador = 'backend/src/VendasEmAberto.Importador'
$banco = 'C:\dados-locais\vendas.sqlite'
$backupAntesDaMigration = 'C:\dados-locais\vendas-antes-da-migration.sqlite'
dotnet run --project $projetoImportador -- backup $banco $backupAntesDaMigration
```

O backup lê a origem sem escrita, aceita schema atual ou prefixo conhecido de migrations, não
executa `Migrate`/`EnsureCreated`, inclui transações confirmadas em WAL e valida integridade,
FKs, schema, revisão e conteúdo após reabertura. Só publica o destino depois da verificação e
nunca o sobrescreve. Código 0 significa criado e verificado; 2 caminho/schema inválido, 3
colisão ou lease ocupado e 4 indisponibilidade/falha. A saída padrão não contém caminhos nem
registros. Guarde o backup de recuperação fora do repositório e com acesso restrito.

O snapshot inclui o banco completo: lotes v1 e v2, digest do XLSX e do manifesto, finalidade,
escopo, hash da fonte, origens físicas, vínculos de entidades e os sete totais. Escritas
comerciais posteriores atualizam o snapshot financeiro/revisão, sem reescrever a proveniência
nem os metadados do lote; confirme isso por nova consulta e, quando necessário, por restauração
offline do backup verificado.

Esse backup pré-migration é salvaguarda para retorno, não é automaticamente o backup exigido
por `aplicar`: depois da migration, qualquer mudança de estado torna-o diferente do destino.
Em banco novo, não existe estado anterior a salvaguardar; prepare o arquivo novo na etapa 1.
Em ambos os casos, o banco operacional só pode iniciar a nova versão após backup compatível
verificado quando houver estado/migration a proteger e autorização de mudança própria.

### 3. Preparar, validar e aplicar a primeira carga (sempre offline)

Preserve o original privado e gere o modelo em um caminho novo. Preencha manualmente uma
cópia, usando somente informações conferidas; o importador não abre a fonte heterogênea nem
deduz pagamento por texto/cor. `validar` e `previa` não abrem nem criam SQLite:

```powershell
$projetoImportador = 'backend/src/VendasEmAberto.Importador'
$modelo = 'C:\dados-locais\modelo-vazio.xlsx'
$planilha = 'C:\dados-locais\lote-conferido.xlsx'
dotnet run --project $projetoImportador -- modelo $modelo
dotnet run --project $projetoImportador -- validar $planilha
dotnet run --project $projetoImportador -- previa $planilha
```

Resolva todos os erros, confira os sete totais e a completude do mapa de origens contra o
original por revisão humana. Copie `LoteId` e `Digest SHA-256` exibidos pela prévia; não os
invente nem reutilize para conteúdo alterado. Com a API parada, crie um backup novo do banco
vazio já preparado. É este snapshot exato que acompanha a aplicação; se o banco mudar depois
do backup, gere outro. Para um arquivo recém-preparado e ainda vazio, a revisão esperada é
`0`:

```powershell
$banco = 'C:\dados-locais\vendas.sqlite'
$backupParaAplicar = 'C:\dados-locais\vendas-vazio-verificado.sqlite'
$loteId = '<copie-o-LoteId-da-previa>'
$digest = '<copie-os-64-hexadecimais-da-previa>'
dotnet run --project $projetoImportador -- backup $banco $backupParaAplicar
dotnet run --project $projetoImportador -- aplicar `
  $planilha $banco $backupParaAplicar $loteId $digest 0
```

A carga não inicia a API, não faz retry e não mescla dados. Um lote e todo o snapshot financeiro
são confirmados em uma transação SQLite única. Código 0 indica aplicado ou já aplicado; 2
confirmação/dados inválidos; 3 conflito de estado/revisão/lease/backup; 4 indisponibilidade;
5 resultado indeterminado. Em código 5, não repita a carga: mantenha a API parada e consulte
o lote para decidir pelo registro durável. O comando também confere novamente digest, lote e
revisão; se o arquivo mudou após a prévia, gere uma nova prévia e confira tudo outra vez.

### 4. Consultar confirmação ou resposta perdida

Use o mesmo banco local e o `LoteId` da prévia. A consulta é somente leitura e não imprime
caminhos nem dados pessoais:

```powershell
dotnet run --project $projetoImportador -- consultar-lote $banco $loteId
```

Código 0 indica registro confirmado e apresenta digest, revisão e totais; 2 indica lote
inexistente/argumentos inválidos; 3 banco ocupado; 4 falha ou indisponibilidade. Se a consulta
ficar indisponível depois de uma aplicação indeterminada, não conclua sucesso nem faça retry
cego: preserve os arquivos e resolva a disponibilidade antes de nova decisão. Após a
confirmação, a API pode ser iniciada novamente com a configuração explícita do banco.

### 5. Abrir a stack de avaliação privada (somente com base explicitamente escolhida)

O launcher não aceita variável herdada nem caminho padrão para avaliação. Com a API parada,
confirme manualmente o destino, o identificador e a finalidade do lote aplicado; então use o
comando proposto abaixo. O launcher gera um segredo efêmero compartilhado pela API e pelo proxy,
define o modo apenas para os processos desta sessão e restaura as variáveis ao encerrar.
O backend aplica migrations compatíveis e falha fechado se não encontrar exatamente um lote v2
com finalidade `Avaliacao`, escopo suportado, sete totais e entidades/vínculos não vazios.

```powershell
& '.\backend\Run-LocalApi.ps1' `
  -StartFrontend `
  -Evaluation `
  -DatabasePath $banco
```

Não abra duas stacks sobre o mesmo arquivo. Reload/reinício usam o mesmo SQLite e preservam as
simulações confirmadas; escolher outra base vazia é a única forma de recomeçar, sem reset ou
restauração automática. O backend oferece `GET /api/v1/sessao` com Bearer e `Cache-Control:
no-store`; responde somente modo local ou modo de avaliação com `loteId` opaco e escopo, sem
caminho/hash/manifesto/segredo. A UI local aguarda essa resposta antes de montar as rotas; em
erro, apresenta aviso acessível e retry, sem ativar dados de demonstração ou sucesso em memória.
Na avaliação, o aviso persistente identifica simulações e seleção parcial; Configurações mostra
somente lote opaco/escopo e as confirmações repetem o aviso de simulação. O modo local comum e a
demonstração não exibem identidade de avaliação. A referência civil continua sendo a do dia de
abertura, sem alterar datas de vencimento. A abertura da stack depende ainda do gate humano de
autorização e revisão descrito neste runbook.

#### Evidência E2E técnica sintética

`cd frontend; npm run test:e2e:local -- --grep "seleção v2 sintética"` percorre
source sintética → candidatos → revisão → seleção parcial → XLSX v2 → SQLite → API → browser
em Chromium desktop e mobile. O cenário executa edição, baixa e correção; consulta IDs, valores
e revisão pela API após reload/reinício; verifica indisponibilidade da API sem fallback; e cria
uma seleção com manifesto/digest e banco alternativos, conferindo a preservação do banco/fonte
principal e da sentinela sintética. O CLI valida prévia, aplicação, totais e consulta do lote.
O fixture e os bancos são temporários, gerados exclusivamente por testes, e as capturas ficam no
diretório Playwright ignorado. Essa evidência técnica não constitui conferência, aprovação ou
autorização humana dos dados.

Os testes automatizam foco/teclado, live region, temas e reflow em viewports reduzidos; não houve
ensaio com leitor de tela real, zoom do sistema operacional ou tecnologia assistiva. Para evitar
retenção de traces/capturas de uma futura avaliação humana, desative gravação de evidências antes
de qualquer sessão com dados aprovados e siga a política de retenção definida pelo responsável.
Os traces desta Change contêm somente fixture sintética e não devem ser reutilizados como
evidência de avaliação humana.

### 6. Restaurar backup com salvaguarda

Restauração substitui o arquivo de destino. Pare a API e todos os consumidores; confirme que
backup e destino são arquivos SQLite locais, distintos, compatíveis e que a pasta do destino
existe. A CLI exige repetir o caminho absoluto normalizado do destino em
`--confirmar-destino`:

```powershell
$backupParaRestaurar = 'C:\dados-locais\vendas-vazio-verificado.sqlite'
dotnet run --project $projetoImportador -- restaurar `
  $backupParaRestaurar $banco --confirmar-destino $banco
```

A ferramenta verifica o backup e o candidato, preserva o estado anterior em uma salvaguarda
`<destino>.salvaguarda-restauracao-<id>.sqlite` e só então publica a substituição. Mantenha
backup e salvaguarda; a saída informa apenas o nome da salvaguarda, não o caminho. Divergência
de confirmação retorna 2, conflito/lease/arquivos auxiliares ativos retorna 3, falha local 4
e resposta indeterminada 5. Nunca apague arquivos `-wal`, `-shm` ou `-journal` manualmente
para forçar a operação.

### Limites e estado de autorização

O lease `.lease` coordena cooperativamente host e CLI, mas não protege contra programas
externos que o ignorem, aliases por links simbólicos ou algumas semânticas de filesystems
remotos. Encerre consumidores externos e respeite locks SQLite/OS. O downgrade de schema não
é automático; retorno de versão exige restauração offline explícita. Os comandos e o runbook
foram exercitados apenas com planilhas e bancos sintéticos temporários; nenhum backup,
restauração, migração ou carga em base operacional foi executado. A ferramenta estar pronta
não significa conferência/aprovação da carteira nem autorização para dados reais.

Para smoke de processo com fixtures sintéticas e as mesmas saídas/códigos, use:

```powershell
Push-Location backend
try {
  dotnet test tests/VendasEmAberto.IntegrationTests/VendasEmAberto.IntegrationTests.csproj `
    --configuration Release --no-restore --filter FullyQualifiedName~ExecutorImportadorProcessTests
} finally {
  Pop-Location
}
```

Execute a partir da raiz do repositório. O `Push-Location` entra em `backend`, onde o
`global.json` seleciona o runner Microsoft.Testing.Platform exigido pelo .NET 10/MSTest SDK.
O teste cria e remove seus próprios XLSX/SQLite em diretório temporário; não fornece um
procedimento para apontar a CLI à planilha original.

## Inventário histórico de 25/11 — não usar como procedimento operacional

## Finalidade e proteção dos dados

Fonte local: `00 - VENDAS LIBERAÇÃO LUIGHI CORRETO.xlsx`, fornecida pelo solicitante.
Inspeção estrutural em **25/11/2026**, sem modificar o arquivo ou importar dados.
Rastreabilidade: [PRD/FON-034](../prd/vendas-em-aberto.md) e
[TDD — estudo estrutural](../tdd/tdd.md).

O XLSX contém dados reais e permanece **fora do versionamento**, conforme a regra
atual de `.gitignore`. Esta documentação pode ser compartilhada sem o arquivo.
Não publicar a planilha, nomes, dados de contato, valores por cliente, capturas ou
transcrições de registros. Testes futuros devem usar dados sintéticos. A regra de
ignore não equivale a criptografia, controle de acesso ou backup.

## Equipe usuária e acesso

Conforme PRD/FON-035, o uso operacional previsto é por uma única equipe específica
da loja, em um computador offline, **sem autenticação de usuários**. Não estão
previstos login, contas individuais, senhas ou perfis de permissão, inclusive na
evolução local. Atendimento e gestão descrevem tarefas, não níveis de acesso.

A necessidade de auth e o público operacional estão definidos; não são pendências
da importação. A escolha de quem confere dados e autoriza a migração é uma
responsabilidade de negócio, sem exigir cadastro dessa pessoa no aplicativo.
Ausência de login não dispensa proteção dos arquivos e backups ou comunicação
local protegida, nem permite comprovar autoria individual dos lançamentos.

## Inventário observado

| Aba | Dimensão declarada | Linhas XML presentes | Observações estruturais |
| --- | --- | --- | --- |
| CONTROLE POR FORA | A1:U580 | 580 | Conteúdo não vazio observado em A:G; dimensão inclui área adicional |
| PREJUIZOS PARA LANÇAR 2026 | A1:J7 | 7 | Conteúdo auxiliar em H; mesclagem I1:J1 |
| PREJUIZOS JÁ LANÇADOS | A1:K67 | 62 | Cabeçalhos nas linhas 1 e 23; mesclagens e conteúdo auxiliar em H:I |
| JÁ ENCERRADOS | A1:J614 | 614 | Mesclagem G301:J301; campos ausentes e tipos heterogêneos |

Dimensões podem incluir formatação e células vazias. Linhas XML incluem cabeçalhos,
anotações e outros elementos; **não representam quantidade de vendas, parcelas ou
clientes**. Nenhuma fórmula de célula foi encontrada nas quatro abas inspecionadas.
Isso não comprova ausência de cálculos manuais ou consistência financeira.

## Colunas principais e mapeamento preliminar

Os sete cabeçalhos abaixo aparecem na primeira linha das quatro abas. O destino é
uma hipótese para discussão, não um schema aprovado nem uma regra de conversão.

| Coluna | Cabeçalho | Destino candidato | Limites da evidência |
| --- | --- | --- | --- |
| A | DATA VENDA | Data civil da venda | Predominam números; também há texto e ausências. Interpretar serial Excel conforme metadados, sem conversão cega de fuso |
| B | CLIENTE | Identificação textual do cliente na venda | Não é chave única de pessoa ou contrato; nomes repetidos não autorizam agrupamento |
| C | PC | Número/identificação da parcela, a confirmar | Predominam números, com exceções textuais; significado, reinício e relação com entrada precisam de confirmação |
| D | VALOR | Valor-base de parcela ou informação de entrada, a confirmar | Mistura números e textos com entrada/forma de pagamento; não assumir total da venda nem extrair o primeiro número automaticamente |
| E | VENCIMENTO | Vencimento histórico de parcela | Números e textos; preservar datas comprovadas, sem recalcular calendário histórico |
| F | STATUS | Evidência para situação e recebimento | Texto livre mistura indicação de pagamento, forma, montante e acréscimos; há também células numéricas e vazias |
| G | DATA PAGTO | Data civil do recebimento, quando comprovada | Números, textos e ausências; indicação de pagamento sem data não autoriza inventar data |

Não há cabeçalhos principais próprios para **CPF, telefone, descrição do cliente,
ID estável de contrato ou total contratual**. Não se afirma que essas informações
estejam ausentes de todas as anotações; sua recuperação e confiabilidade não foram
validadas. Conteúdo fora de A:G não deve ser ignorado nem tratado automaticamente
como registro financeiro.

## Diferenças em relação ao modelo atual

- A aplicação exige CPF e telefone válidos em novos cadastros; a estrutura principal
  da planilha não oferece esses campos. Dados legados incompletos precisam de
  decisão de produto própria, sem identificações fictícias ou alterações silenciosas
  dos validadores.
- A aplicação guarda venda, parcelas e recebimentos com identidades e vínculos.
  A planilha exige descobrir e confirmar os limites de cada contrato; uma linha
  não deve virar uma venda automaticamente.
- A entrada atual é parcela 1 paga, com recebimento contado uma vez. As anotações
  de entrada da planilha não comprovam por si só como ela foi contada em PC ou no
  valor contratado.
- O status administrativo Ativo/Inativo/Prejuízo é distinto da situação financeira.
  Nomes de abas não são equivalência automática desses status. Em particular,
  “JÁ ENCERRADOS” não comprova saldo zero para cada contrato.
- RN-026 soma no total separado de Prejuízo apenas pendências de contratos sem
  recebimentos. A presença em aba de prejuízos não comprova essa elegibilidade.
- O histórico contém informações livres sobre pagamentos e acréscimos. Não aplicar
  novamente a sequência de pagamentos novos para reconstruí-lo nem converter falta
  de evidência em pagamento, estorno ou saldo presumido.

## Decisões pendentes antes da importação

1. Como identificar contratos distintos, inclusive de mesmo nome/data e entre abas?
2. O que PC representa e como a entrada participa da numeração e do total?
3. Qual é a semântica de VALOR em cada tipo de linha e como conferir o total-base?
4. Como tratar indicações de pagamento sem data, forma ou montante comprovados?
5. Qual é a relação das abas de prejuízos e encerrados com status, saldo e pagamentos
   externos? Como tratar possível repetição do mesmo contrato entre abas?
6. Como obter CPF/telefone faltantes ou representar legado incompleto, se autorizado?
7. Como interpretar conteúdo auxiliar, mesclagens e eventuais significados de cores?
   A semântica visual não foi validada com a loja.
8. Quem confere os totais, resolve pendências e autoriza o corte operacional?
   Trata-se de responsabilidade de conferência/aceite, não de autenticação ou
   definição de perfis no aplicativo, já dispensados por FON-035.

Essas perguntas registram bloqueios, não solicitam nem presumem respostas nesta
mudança. O cenário informado para a evolução é um computador offline; banco,
empacotamento desktop e controles operacionais ainda dependem de desenho aprovado.

## Sequência sugerida para a migração futura

1. Preservar original e backup, com acesso restrito e identificação da versão usada.
2. Resolver as ambiguidades de produto e definir o mapeamento aprovado no PRD/TDD.
3. Especificar em OpenSpec a importação e seus critérios de aceite antes do código.
4. Ler para área temporária, preservando origem por lote/aba/linha sem publicar dados
   reais em logs ou relatórios públicos; separar erros de avisos.
5. Mostrar prévia de contratos, parcelas, recebimentos e pendências. Não gravar
   silenciosamente casos ambíguos nem fabricar histórico para fechar saldos.
6. Conciliar quantidades e valores-base, recebidos e pendentes por universo/status,
   sem somar entrada ou alocações duas vezes e sem duplicar contratos entre abas.
7. Validar reimportação segura, transação e recuperação em base isolada, incluindo
   restauração efetiva de backup.
8. Obter conferência responsável e executar carga definitiva apenas com autorização
   própria, registrando resultado do lote e pendências reais.

## Método e limites desta documentação

Foi feita leitura somente do pacote ZIP/XML do XLSX com bibliotecas padrão do
PowerShell/.NET: workbook, relacionamentos, strings compartilhadas e worksheets.
Foram conferidos nomes das abas, cabeçalhos, dimensões, linhas presentes, tipos
físicos, fórmulas e mesclagens. Nenhum arquivo auxiliar com dados foi criado.

Não houve recálculo em Excel, validação integral de datas, deduplicação, contagem
de contratos, conciliação monetária, homologação com a loja, implementação de
importador ou gravação em banco. A inspeção estrutural não constitui validação
contábil. Não foi criada nova Change OpenSpec porque esta entrega cataloga a fonte
e registra a clarificação de público e ausência de autenticação no planejamento,
sem alterar capacidades implementadas ou especificações vigentes do sistema.
