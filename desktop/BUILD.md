# Build Windows x64

Execute na raiz do repositório em Windows com .NET SDK 10, toolchain Rust/MSVC e
Node/npm disponíveis. Os comandos publicam somente a API e o Importador; não alteram
os modos Angular existentes.

```powershell
.\desktop\scripts\publish-backend.ps1
npm --prefix desktop run tauri -- build --no-bundle
npm --prefix desktop run tauri -- bundle --bundles nsis
```

Os diretórios completos de saída ficam em `desktop/publish/api/` e
`desktop/publish/importador/`. A configuração Tauri copia cada diretório sem achatar
sua estrutura para `$RESOURCE/backend/api/` e `$RESOURCE/backend/importador/`.
Os publishes são ignorados pelo Git e podem ser recriados pelo script.
Os lockfiles dos projetos .NET incluem o target `net10.0/win-x64`; sem ele, o SDK
10.0.404 recusa `RestoreLockedMode=true` com NU1004 ao publicar o RID autocontido.
O target foi registrado por `dotnet restore <projeto> --runtime win-x64 --force-evaluate`
para API e Importador, preservando as versões resolvidas; em seguida, o script acima
publicou ambos com restauração bloqueada.
O asset original de identidade fornecido fica em `frontend/public/imgs/logoTCC.png`.
`frontend/public/favicon.png` é uma derivação quadrada transparente, centralizada e
sem recorte; o index referencia esse PNG em demo, local e desktop. `npm run icons`
usa o CLI Tauri fixado e esse favicon como entrada quadrada para gerar os ícones
Windows (`desktop/src-tauri/icons/icon.ico`), mantendo uma única fonte visual.
Verificado em 01/12/2026: fonte original RGBA 1448×1086; favicon 512×512 RGBA com
canvas transparente e sem recorte; Tauri CLI 2.13.0 gerou `icon.ico` Windows. O Release
`desktop/target/release/vendas-em-aberto-desktop.exe` foi reconstruído e a extração do
ícone associado ao executável retornou 32×32. `npm run verify:desktop-compositions`
validou arquivo/referência favicon nos builds demo, local e desktop, além da presença
de Tauri somente na composição desktop. Isso valida os assets/builds, não a distribuição
por instalador nem o teste em VM limpa.

O Tauri executa `npm --prefix ../frontend run start:desktop` no modo de
desenvolvimento e `npm --prefix ../frontend run build:desktop` ao empacotar. O build
Angular desktop usa `dist/vendas-em-aberto-desktop/browser/`, separado da saída web,
com otimização de produção e provider substituído; os modos demo e local permanecem
nas configurações existentes. Para verificar as composições:

```powershell
npm --prefix frontend run verify:desktop-compositions
```

O verificador compila demo, local e desktop, confirma `index.html`, exige que apenas
desktop contenha a detecção `isTauri` e que nenhum bundle contenha acesso ao bridge
IPC `__TAURI_INTERNALS__`.

## Canal privado API/supervisor

Somente `Backend__ModoDesktop=true` ativa o protocolo; ausente ou `false`, a API
mantém o fluxo API-only e não lê stdin nem exige stdout redirecionado. No modo
desktop, o supervisor fornece stdin/stdout redirecionados e envia a primeira linha
JSON `{"version":1,"type":"start","nonce":"<Base64 canônico de 32 bytes>"}`.
A API valida a versão e o nonce antes de adquirir o lease ou preparar o banco.

Depois da preparação do armazenamento e de `WebApplication.StartAsync()` concluir
(incluindo `ApplicationStarted`), a API escreve e descarrega em stdout
`{"version":1,"type":"ready","nonce":"<mesmo nonce>"}`. Mensagem inicial
inválida/EOF encerra antes de publicar prontidão. Após `ready`, o supervisor pode
enviar `{"version":1,"type":"shutdown","nonce":"<mesmo nonce>"}`; EOF também
solicita `StopApplication`. Mensagem de shutdown inválida ou de versão/nonce
diferente encerra de forma bloqueante. O canal não publica Bearer, nonce em logs,
controle HTTP ou endpoint público de shutdown.

O supervisor nativo resolve somente `$RESOURCE/backend/api/VendasEmAberto.Api.exe`
por caminho absoluto e inicia o EXE diretamente (sem `PATH`, shell ou argumentos
com segredo). Limpa o ambiente herdado e fornece apenas variáveis Windows/runtime
necessárias, `Production`, modo desktop explícito, avaliação desligada, banco
exclusivo recebido pelo chamador e porta fixa 5070; o segredo aleatório de 32 bytes
é mantido em memória protegida contra zeroização e passado somente no ambiente do
filho. O nonce do protocolo é separado do Bearer. O processo tem stdin/stdout/stderr
privados redirecionados; a API fixa o listener em `127.0.0.1`.

Limite de ameaça: este isolamento protege contra configuração ambiental acidental,
não contra código executado pela mesma conta Windows com capacidade de inspecionar
processos/memória ou arquivos; não promete cofre de credenciais nem criptografia da
base. A execução standalone do supervisor ainda não está ligada ao startup da janela:
isso permanece bloqueado até existir o backup pré-startup da tarefa 3.2. O Job Object,
associação antes da retomada e garantia contra órfãos são tratados separadamente na
tarefa 2.5; o supervisor desta etapa não os declara concluídos.

Os lockfiles NuGet dos projetos passaram a registrar também o grafo `net10.0/win-x64`
do SQLite nativo (`SQLitePCLRaw.lib.e_sqlite3` 2.1.14). Nenhuma versão de pacote
existente foi trocada; a entrada de runtime é necessária para restauração bloqueada
do publish autocontido Windows.

O script fixa `Release`, `win-x64`, `--self-contained true`,
`PublishTrimmed=false`, `PublishSingleFile=false` e `PublishAot=false`; não publica
em `bin/obj` nem altera os projetos .NET.

## Verificação registrada

Em 1º de dezembro de 2026, o script publicou API e Importador e os executáveis
foram exercitados diretamente de `desktop/publish/`, fora de `bin/obj`:

- API: iniciou com segredo e banco sintéticos temporários, respondeu `Healthy` em
  `127.0.0.1:54783` e foi encerrada pelo teste.
- Importador: `VendasEmAberto.Importador.exe modelo-v2 <arquivo-temporário>` retornou
  sucesso e criou uma planilha modelo sintética.
- Os dois diretórios contêm EXE, `.deps.json`, `.runtimeconfig.json`, `hostfxr.dll`,
  `hostpolicy.dll`, `coreclr.dll` e `e_sqlite3.dll`. O publish da API também contém
  `appsettings.json` e `appsettings.Development.json`.
- `npm run build` Angular existente passou e gerou `frontend/dist/vendas-em-aberto`,
  usado como `frontendDist` temporário da estrutura Tauri.
- `npm --prefix desktop run tauri -- build --no-bundle` gerou o executável Tauri
  Release Windows x64. O bundle NSIS de verificação gerou
  `desktop/target/release/bundle/nsis/Vendas em Aberto Piloto Desktop_0.1.0_x64-setup.exe`
  (45.055.920 bytes). O script NSIS contém exatamente 361 entradas da publicação
  da API e 223 do Importador, comparadas com a contagem recursiva dos diretórios;
  confirmou os destinos separados `backend/api/` e `backend/importador/` e inclui
  os EXEs, runtime .NET, configurações e DLL nativa SQLite.
- O bundle é apenas candidato técnico: instalação offline, comportamento per-user,
  WebView2 offline e ciclo de instalação/desinstalação serão verificados nas tarefas
  posteriores de distribuição; não foram testados aqui.

## Candidato NSIS com WebView2 offline — 01/12/2026

`tauri.conf.json` declara `bundle.windows.nsis.installMode = currentUser` e
`bundle.windows.webviewInstallMode.type = offlineInstaller`. A identidade do pacote
continua `Vendas em Aberto Piloto Desktop`, versão `0.1.0`, identificador
`br.com.mercadaodosoculos.vendasemaberto.pilotodesktop`; o alvo de bundle é somente
NSIS. A compilação `npm --prefix desktop run tauri -- build --bundles nsis` passou
com Rust 1.100.1 e gerou:

- `desktop/target/release/bundle/nsis/Vendas em Aberto Piloto Desktop_0.1.0_x64-setup.exe`
- Tamanho: 345.125.268 bytes (329,14 MiB).
- SHA-256: `2FFD92D4AE67DB47B5C893A4486193C656A1D42B0C1F4B00B158CADCF99F23C1`.
- Metadados do executável: ProductName/Description `Vendas em Aberto Piloto Desktop`,
  ProductVersion/FileVersion `0.1.0`; assinatura Authenticode: `NotSigned`, conforme
  previsto para o piloto privado.

A geração passou com a opção offline e produziu o pacote grande esperado. Em
01/12/2026, o usuário relatou ter instalado e usado offline este candidato num PC sem
componentes de programação, aberto pelo atalho, visto o estado vazio e confirmado a
persistência de dados sintéticos após fechar/reabrir sem rede. O relato não foi
reproduzido/inspecionado pelo agente; versão/build/arquitetura do Windows, estado do
WebView2 e conferência independente do hash no destino não foram informados. Esse
resultado é evidência declarada de funcionamento básico offline, não comprova o
conteúdo extraído do setup, cenário WebView2 presente/ausente, a matriz em VM Windows
11 x64, prompts/permissões ou ciclo de manutenção. O conteúdo/autocontenção dos
diretórios de API e Importador consta da auditoria NSIS anterior acima; inventário
completo de licenças transitivas também não foi aprovado (ver `DEPENDENCIES.md`).
Este SHA identifica somente este candidato e deixa de valer após qualquer rebuild.
O roteiro está em `desktop/TESTE-MAQUINA-LIMPA.md`; seus passos básicos foram
reportados pelo usuário, mas o roteiro completo e a matriz continuam pendentes.

Na tarefa 1.3, `npm run verify:desktop-compositions` passou para demo, local e desktop.
Como servidores Angular locais existentes mantinham o binário Lightning CSS bloqueado
em `frontend/node_modules`, a instalação e os três builds foram executados em uma
cópia isolada de validação sob `%LOCALAPPDATA%\Temp\opencode`; nenhum processo do
usuário foi encerrado. Demo e local não contêm detecção Tauri nem bridge IPC; desktop
contém a detecção `isTauri`, sem bridge IPC. A configuração de produção e o comando do
workflow GitHub Pages não foram alterados.

Na tarefa 2.1, os quatro testes de processo comprovaram que versão/nonce de início
inválidos não criam banco nem publicam prontidão; sem handshake, não há banco ou
`ready`; após handshake e `ApplicationStarted`, `ready` contém o nonce e `/health`
responde; EOF e shutdown privado válido liberam o lease. Verificações executadas no
diretório `backend/` com .NET SDK 10.0.404 e Microsoft.Testing.Platform:

- `dotnet test --project tests/VendasEmAberto.IntegrationTests/VendasEmAberto.IntegrationTests.csproj --no-restore --filter "FullyQualifiedName~SupervisaoDesktopProcessTests"`: 4 aprovados.
- `dotnet test --project tests/VendasEmAberto.IntegrationTests/VendasEmAberto.IntegrationTests.csproj --no-restore`: 286 total, 283 aprovados, 3 ignorados por exigirem fixtures sintéticas E2E externas, nenhum falhou.
- `dotnet test --project tests/VendasEmAberto.UnitTests/VendasEmAberto.UnitTests.csproj --no-restore --filter "FullyQualifiedName~ConfiguracaoBackendTests"`: 37 aprovados.

Na tarefa 2.2, o publish `win-x64` foi regenerado pelo script oficial para incluir o
protocolo da tarefa 2.1. Com Rust 1.100.1/Rustup instalado em
`%LOCALAPPDATA%\Temp\opencode\rust`, as verificações em `desktop/src-tauri/` passaram:

- `cargo fmt --check` e `cargo check --locked --target x86_64-pc-windows-msvc`.
- `cargo test --locked --target x86_64-pc-windows-msvc supervisor::tests -- --nocapture`: 2 aprovados.
- O teste executou o EXE autocontido publicado com variáveis hostis sintéticas e comprovou banco/porta fixos, health e listener somente em `127.0.0.1`, nonce de sessão e ausência do segredo nos argumentos, stdout, stderr e resposta. A porta 5070 estava ocupada por uma API local anterior; após identificação, o PID 7812 foi encerrado com autorização do usuário. Nenhum processo alheio foi contatado pelo teste.
- Na verificação 2.2, `cargo check` reportou dependências ainda não consumidas que estavam previstas para integração; `reqwest` passou a ser utilizado na tarefa 2.3. `tauri-plugin-single-instance` e `windows` continuam reservadas às tarefas posteriores.

O supervisor permanece como componente testável ainda não ligado ao startup, até a
salvaguarda prévia da tarefa 3.2. Naquele ponto do histórico, instância única e
proteção contra órfãos/Job Object ainda estavam pendentes; foram verificadas nas
seções das tarefas 2.4–2.5 abaixo.

Na tarefa 2.3, o supervisor consome continuamente stdout/stderr do filho, aceita
`ready` apenas com versão 1 e nonce exato da execução corrente e expira sem prontidão
após 30 segundos, encerrando o filho e invalidando a sessão. A consulta HTTP fica
bloqueada antes do marcador; depois dele, usa somente
`GET http://127.0.0.1:5070/api/v1/sessao`, Bearer nativo, sem proxy de ambiente ou
redirect e timeout de 30 segundos. Somente resposta 2xx com `modo: "Local"` valida a
sessão; a morte do filho limpa os estados de prontidão/sessão na próxima verificação.

Verificação Windows x64 do componente, com publish sintético atualizado:

- `cargo test --locked --target x86_64-pc-windows-msvc supervisor::tests -- --nocapture`: 7 aprovados. Cobre nonce/versão incorretos, filho lento e encerrado, expiração, sessão não consultada antes de `ready`, sessão Local autenticada após o marcador, e listener pré-existente que responde Healthy sem receber requisições/Bearer nem ser encerrado.
- O caso feliz confirmou que `ready` precede a consulta autenticada e que a morte/saída do processo invalida a sessão. O teste do listener ocupou 5070 em loopback com servidor sintético da própria suíte; o filho falhou fechado no bind e o listener continuou aceitando conexão após a verificação.
- `cargo check --locked --target x86_64-pc-windows-msvc` e `cargo fmt --check`: passaram; Cargo reporta apenas as dependências `tauri-plugin-single-instance` e `windows` ainda reservadas às tarefas 2.4–2.5.

O supervisor continua não integrado ao startup da janela; o backup pré-startup da
tarefa 3.2 permanece pré-requisito. Não há retry, adoção de listener existente ou
promessa de rollback.

Na tarefa 2.4, `tauri-plugin-single-instance` foi registrado como primeiro e único
plugin do Builder. O callback procura somente a janela `main` e tenta desminimizar,
exibir e focar a janela existente; o plugin conserva o mutex/recurso até o cleanup
normal da aplicação.

Verificação Windows x64 do executável nativo debug (`cargo build --locked --target
x86_64-pc-windows-msvc`): duas aberturas rápidas deixaram uma instância com uma janela
principal; em uso, a segunda abertura preservou a PID primária, restaurou a janela
minimizada e a trouxe ao primeiro plano (foreground PID igual à PID primária). Os
dois cenários observaram zero processos `VendasEmAberto.Api`; nenhum backup ou
preparação foi executado, pois integrar o startup do backend continua proibido até a
tarefa 3.2. Assim, esta verificação prova a exclusão de duplicatas sem afirmar que
existe backend único ativo nesta etapa.

Limitação do probe: `npm --prefix frontend run build:desktop` não conseguiu resolver
o builder `@angular/build:application` no `node_modules` deste checkout; portanto os
ensaios cobriram a janela nativa Tauri, sem alegar carregamento/validação do bundle
Angular. O comportamento de instância única e foco é do plugin nativo. `cargo check`
Windows x64 e `cargo fmt --check` passaram.

Na tarefa 2.5, cada processo próprio é criado com a thread primária suspensa,
associado a um Job Object privado com `KILL_ON_JOB_CLOSE` e só então retomado. O
supervisor guarda o handle do Job até o fim; shutdown normal envia a mensagem privada,
aguarda até 10 segundos e termina o Job se o filho não sair. Falhas de associação,
localização/abertura da thread ou retomada terminam o filho e bloqueiam o uso. Os
handles de Job não são herdáveis; `Command` mantém os handles padrão de I/O restritos
ao filho, e nenhum comando permite herdar o handle do Job.

Verificações Windows x64 com filhos sintéticos:

- `cargo test --locked --target x86_64-pc-windows-msvc supervisor::tests -- --nocapture`: 8 aprovados. Inclui shutdown privado gracioso e término forçado pelo Job ao atingir 10 segundos.
- `cargo test --locked --target x86_64-pc-windows-msvc job::tests -- --nocapture`: 3 aprovados, 1 fixture ignorado por padrão. Verifica encerramento abrupto do pai antes e depois do spawn (o filho atribuído terminou ao fechar o Job), falha de associação com filho suspenso sem execução de marcador e handle do Job não herdável.
- Todos os processos usados nesses testes foram iniciados pela própria suíte; não houve encerramento de processo alheio. O Job Object do supervisor permanece isolado e sem integração com startup até a salvaguarda da tarefa 3.2.
- `cargo check --locked --target x86_64-pc-windows-msvc` e `cargo fmt --check`: passaram sem avisos de dependências ou código.

Na tarefa 3.1, `dados.rs` resolve somente `%LOCALAPPDATA%\VendasEmAberto-PilotoDesktop\vendas.sqlite`, cria apenas o diretório exclusivo e recusa raiz inválida, destino de banco que seja pasta ou link simbólico. A resolução não cria o arquivo SQLite: a criação/schema vazio sem seed é responsabilidade do host API existente. `iniciar_api` não recebe caminho de banco selecionável; obtém o destino fixo pelo resolvedor. Não há plugin/capability de picker, importação ou manutenção genérica no Tauri. O helper de supervisor e o startup continuam sem conexão até a salvaguarda pré-startup da tarefa 3.2.

Verificações com dados descartáveis:

- `cargo test --locked --target x86_64-pc-windows-msvc dados::tests -- --nocapture`: 3 aprovados; criam somente subpasta sintética em `%TEMP%`, não criam/semeiam banco, resolvem o mesmo caminho em reabertura e recusam configurações/destinos inválidos.
- `dotnet test --project tests/VendasEmAberto.IntegrationTests/VendasEmAberto.IntegrationTests.csproj --no-restore --filter "FullyQualifiedName~Host_PreparaBancoVazioAntesDeResponderHealth|FullyQualifiedName~PreparacaoRepetidaNoStartupPreservaVendaERevisao"`: 2 aprovados. Com base temporária, o host prepara banco vazio sem seed e uma execução subsequente preserva ID e revisão da venda sintética.
- Nenhum backend foi iniciado contra a base persistente do piloto nem contra a base padrão/avaliação. Os testes .NET usam diretório temporário descartável; a salvaguarda da tarefa 3.2 continua obrigatória antes de qualquer startup comercial ligado ao aplicativo.

Na tarefa 2.6, o supervisor mantém estados explícitos de espera, pronto, erro,
encerrando e encerrado. A sessão só libera encaminhamento quando o filho permanece
vivo; queda observada invalida prontidão/sessão e `pode_encaminhar()` falha fechado.
Falhas de consulta também entram em erro; não há restart, retry automático nem
promessa de rollback de comandos enviados.

Verificação Windows x64 com dados e filhos sintéticos:

- `cargo test --locked --target x86_64-pc-windows-msvc supervisor::tests -- --nocapture`: 11 aprovados, incluindo morte do processo durante consulta HTTP, bloqueio de encaminhamento, transição para erro sem retry e saída graciosa/forçada.
- O teste de queda durante consulta executou o listener HTTP no próprio filho Tauri-supervisionado, encerrou-o antes da resposta e confirmou falha de sessão, ausência de encaminhamento e liberação da porta 5070 para reabertura. A verificação não antecipa IPC de comandos, previsto para tarefas posteriores.
- O caso de shutdown confirmou que, após a saída, novas operações são bloqueadas e a porta é reaberta sem restart automático. Nenhum teste promete rollback.
- `cargo fmt --check`, `cargo check --locked --target x86_64-pc-windows-msvc` e `openspec validate desktop --strict`: passaram.
- Limitação: não foi testado comando comercial em voo; a ponte/IPC comercial ainda não está no escopo concluído. Na conclusão da tarefa 2.6, o supervisor permanecia desconectado do startup; após implementar a salvaguarda na tarefa 3.2, o setup protegido foi ligado conforme registrado abaixo.

Na tarefa 3.2, `iniciar_api` agora resolve o executável empacotado e o destino fixo; se o SQLite existir, exige a CLI `backend/importador/VendasEmAberto.Importador.exe backup <origem> <destino-novo>` com saída zero e arquivo resultante não vazio antes de criar o host API. A CLI permanece responsável por lease, snapshot consistente (inclusive WAL), integridade, schema conhecido e equivalência do backup. Destinos usam timestamp UTC Unix + nonce aleatório em `backups/`; colisão, erro/saída não zero, destino indisponível, backup vazio ou origem inválida bloqueiam o host. Não apagamos backups/artefatos automaticamente. No primeiro uso sem arquivo, não se cria backup e a API prepara o schema vazio existente sem seed.

O setup Tauri agora chama esse caminho protegido, aguarda prontidão autenticada da sessão Local e guarda o supervisor para shutdown no encerramento. Se a salvaguarda ou handshake falhar, o setup aborta e não libera a API. Não executei o aplicativo final contra `%LOCALAPPDATA%` real; a orquestração nativa foi exercitada exclusivamente em diretórios temporários descartáveis. O teste de backup corrompido confirma erro preservando bytes; a sequência do setup é `backup? -> spawn API`, sem caminho alternativo que pule a salvaguarda.

Retenção: não existe limpeza automática. Cada abertura com banco existente pode acrescentar aproximadamente o tamanho integral do SQLite ao consumo de `%LOCALAPPDATA%\VendasEmAberto-PilotoDesktop\backups`; WAL e conteúdo consistente são incorporados pelo serviço de backup, não copiados como sidecars. Qualquer limpeza é manual, com o aplicativo fechado, depois de verificar que uma salvaguarda independente e necessária está válida; remover backup reduz opções de recuperação.

Verificações Windows x64:

- `cargo test --locked --target x86_64-pc-windows-msvc backup::tests -- --nocapture`: 5 aprovados. Cobrem primeiro uso sem CLI/backup, importador absoluto sob recurso, backup CLI autocontido de SQLite sintético válido, origem corrompida sem alteração e diretório `backups` indisponível sem sobrescrita.
- `cargo test --locked --target x86_64-pc-windows-msvc supervisor::tests -- --nocapture`: 11 aprovados; regressão de prontidão/sessão/queda, encerramento gracioso com nonce e limite de 10s.
- `cargo test --locked --target x86_64-pc-windows-msvc dados::tests -- --nocapture`: 3 aprovados.
- `dotnet test --project tests/VendasEmAberto.IntegrationTests/VendasEmAberto.IntegrationTests.csproj --no-restore --filter "FullyQualifiedName~BackupBancoSqliteTests|FullyQualifiedName~Inicializar_RecusaHistoricoDeMigracaoFuturoSemAlterarSeusBytes"`: 10 aprovados. Incluem snapshot com WAL ativo, lease ocupado, schema incompatível/histórico futuro e arquivo corrompido; origem não é migrada ou sobrescrita.
- `cargo fmt --check` e `cargo check --locked --target x86_64-pc-windows-msvc`: passaram. `openspec validate desktop --strict` passou.
- Limitação: indisponibilidade do destino foi testada com o nome `backups` ocupado por arquivo; não foi simulado volume fisicamente sem espaço. O bundle Angular e o setup Tauri não foram executados nesta tarefa; apenas o binário Rust compilou e as rotinas de backup/API foram exercitadas com subprocessos e dados sintéticos.

Na tarefa 3.3, `desktop/RECUPERACAO.md` registra o procedimento PowerShell offline com o Importador instalado, app/API fechados, conferência do destino, salvaguarda anterior, confirmação exata e conferência posterior; não usa `dotnet`, SDK, cópia de WAL/SHM nem IPC de manutenção.

Verificações Windows x64 somente com arquivos temporários:

- O teste `backup::tests::cli_autocontida_recusa_destino_ativo_backup_invalido_e_confirmacao_errada_e_restaura_offline` executou o `VendasEmAberto.Importador.exe` autocontido publicado: destino ativo/lease ocupado retornou código 3; backup inválido e confirmação diferente retornaram código 2 sem alterar o destino; a confirmação exata restaurou com código 0 e produziu salvaguarda; a API reabriu o banco restaurado.
- `dotnet test --project tests/VendasEmAberto.IntegrationTests/VendasEmAberto.IntegrationTests.csproj --no-restore --filter "FullyQualifiedName~RestauradorBancoSqliteTests|FullyQualifiedName~Cli_RestaurarExigeConfirmacaoDoDestinoEConservaSalvaguarda"`: 10 aprovados, sem warnings após remover `using` duplicado. Inclui reabertura com a mesma venda sintética, ID, valor e revisão, além de backup/salvaguarda verificáveis, destino ocupado, backup inválido e confirmação obrigatória. O subteste de processo C# é executado via `dotnet run`; a execução sem SDK foi coberta separadamente pelo teste nativo do EXE autocontido.
- `cargo fmt --check`, `cargo check --locked --target x86_64-pc-windows-msvc` e `openspec validate desktop --strict`: passaram.
- Limitação: não foi feita recuperação em instalador aplicado a uma máquina limpa; teste de CLI usou o publish autocontido do piloto e banco temporário. O procedimento instalado ainda depende da localização única do Importador sob `Programs\...\resources\backend\importador`; se zero ou vários arquivos forem encontrados, o runbook manda parar, sem escolher arbitrariamente.

Na tarefa 4.1, `ipc.rs` definiu `OperacaoIpc` com 12 variantes fechadas, `PedidoIpc` e `RespostaIpc` de status/corpo textual, e um mapeador puro que valida objetos, chaves, IDs, datas, enums, centavos inteiros e revisão textual antes de produzir apenas método/caminho relativo das rotas já publicadas. Corpos financeiros passam textualmente sem reserialização ou transformação; não há campos de host, URL, porta, header ou caminho no envelope. A matriz completa está em `desktop/IPC.md`.

Verificação Windows x64: `cargo test --locked --target x86_64-pc-windows-msvc ipc::tests -- --nocapture`: 5 aprovados, cobrindo todas as 12 rotas/métodos, enum fechado, codificação de ID, parâmetros extras reservados, caminho/comando arbitrário, corpo desconhecido, valor financeiro decimal e passagem textual sem alteração. `cargo fmt --check`, `cargo check --locked --target x86_64-pc-windows-msvc`, `git diff --check` e `openspec validate desktop --strict` passaram. O mapeador não realiza I/O; cliente HTTP/redirect/retry pertence à tarefa 4.2.

Na tarefa 4.2, o supervisor encaminha somente `PedidoIpc` mapeado por allowlist, após verificar processo e sessão prontos, com host fixo loopback e Bearer mantido no Rust. O cliente `reqwest` desativa proxy, redirects e retries, usa timeout de 30s e emite um único `.send()`; status/corpo são preservados. Antes de retornar a resposta, verifica novamente a vida do processo. Falha após o envio não reenvia comandos e pode ter resultado indeterminado, sem alegação de rollback.

Verificação Windows x64: suíte completa `cargo test --locked --target x86_64-pc-windows-msvc -- --nocapture`: 32 aprovados, 1 fixture ignorada intencionalmente. Inclui redirect `302` não seguido (uma conexão, Bearer só no loopback e corpo/status preservados), filho morto antes do envio sem I/O, timeout e perda após envio de escrita sem retry; demais testes de supervisor, backup, IPC e Job Object também passaram. `cargo fmt --check` e `cargo check --locked --target x86_64-pc-windows-msvc` passaram sem warnings. `openspec validate desktop --strict` e `git diff --check` passaram.

Na tarefa 4.3, o setup cria a única janela `main` com `on_navigation` restrito à origem Tauri local (e, apenas em debug, ao `127.0.0.1:4200` exato); um foco de segunda instância recebido antes da criação da janela é aplicado assim que ela existe. `build.rs` declara somente `encaminhar_operacao` no AppManifest; a capability local `main-window-local` autoriza esse comando apenas à janela principal e não configura origens remotas. CSP conserva styles inline necessários ao Angular e assets locais (`self`, `asset:`, `data:`), scripts ficam em `self` sem `unsafe-eval` e `connect-src` limita a ponte IPC. Não há plugins shell, HTTP, filesystem ou dialog.

O primeiro build mostrou que o Angular injetava critical CSS e um script inline para alternar o carregamento de estilos; isso não seria permitido pela CSP de scripts. A configuração desktop agora mantém minificação/otimização e desativa somente `styles.inlineCritical`. Assim, `index.html` referencia o CSS e JavaScript externos, sem tags `<style>` ou scripts inline, e o estilo continua sujeito à política `style-src 'self' 'unsafe-inline'` necessária para estilos inline do Angular.

Verificações Windows x64: `npm ci` restaurou 302 pacotes do lockfile, sem alterar `package.json`/`package-lock.json`; auditoria reportou zero vulnerabilidades. O npm avisou que quatro scripts de instalação não foram aprovados (`@parcel/watcher`, `esbuild`, `lmdb`, `msgpackr-extract`); ainda assim o build de produção desktop completou. `npm run verify:desktop-compositions` passou para build demo, local e desktop; para o desktop também confirmou ausência de style/script inline, CSS externo não vazio e 7 assets de imagem locais. O bundle inicial desktop é 349,01 kB (CSS 28,09 kB). Em Rust, 35 testes passaram e 1 fixture foi ignorada; cobrem allowlist de capability, origem local permitida, host remoto, host parecido, credenciais e porta de desenvolvimento diferente. `cargo fmt --check`, `cargo check --locked --target x86_64-pc-windows-msvc`, `openspec validate desktop --strict` passaram; Tauri build gerou/validou AppManifest, capability e schemas ACL.

Limitação registrada: não foi aberto o aplicativo Tauri nem produzido/testado instalador nesta tarefa; portanto a renderização dentro do WebView2 e enforcement runtime do ACL não foram observados diretamente. A origem/navegação e capability foram testadas em código/configuração e o bundle real foi auditado; a validação nativa/instalador continua no escopo das tarefas posteriores de empacotamento e aceite, sem alegar sucesso runtime.

Na tarefa 4.4, `HttpBackendDesktop` traduz apenas as 12 combinações de operação/rota já allowlisted para `encaminhar_operacao`, mantendo `FonteVendasHttp` e `SessaoHttp`. URLs absolutas, caminhos/métodos desconhecidos, query extra/duplicada e query em escrita falham localmente antes do IPC; Rust revalida no lado nativo. Status/body são materializados como `HttpResponse`/`HttpErrorResponse`; erros Problem Details e JSON inválido mantêm o status original. Falha de IPC é status 0. `unsubscribe` apenas ignora a resposta tardia e não promete cancelamento/rollback.

Verificação: teste direcionado `npm test -- --watch=false --include=src/app/nucleo/dados/http-backend-desktop.spec.ts`: 8 aprovados, cobrindo mapa das 12 operações, ID com caracteres reservados, revisão textual acima de 2^53, centavos/data, erro 409 Problem Details, JSON inválido, rejeição antes do IPC, falha de transporte e unsubscribe sem rollback. Suíte completa `npm test -- --watch=false`: 590 aprovados em 48 arquivos. `npm run verify:desktop-compositions` passou: demo/local continuam sem Tauri nem IPC; desktop inclui ambos, CSS externo e sete imagens locais sem inline CSS/script. `npx prettier --check` nos arquivos TS/JSON modificados passou.

Na tarefa 4.5, a composição desktop mantém `ControleConfirmacoes` como serviço global root e `HttpBackendDesktop` não instala comandos por componente; a confirmação continua inscrita até o resultado mesmo se a tela navegar. Depois de erro status 0, o controlador conserva a operação como incerta, bloqueia nova escrita e aceita somente conferência/leitura seguida de reconhecimento explícito. Não há replay automático após perda de resposta. Teste Angular de integração com o `HttpBackendDesktop`, `FonteVendasHttp` e `ControleConfirmacoes` simula commit sintético seguido de perda: confirma uma chamada `alterar_status`, bloqueia outro comando, lê o estado persistido sintético via operação IPC `consultar_venda` e reconhece sem segunda escrita. Regressão de UI `detalhes-venda.status-fonte.spec.ts` passou 6 testes, incluindo navegação enquanto envio permanece ativo.

Verificação backend real e isolada: `RegistrarPagamentoEndpointTests.PostRecebimento_RespostaDescartadaDepoisDoCommitNaoDuplicaBaixaPersistida` executa o endpoint ASP.NET Core contra SQLite temporário, descarta a resposta HTTP depois do commit e consulta o detalhe novamente; a revisão avançou uma vez, centavos recebidos = 10.000, quantidade paga = 1 e existe um único recebimento. O handler confirma exatamente uma requisição de escrita. Outro teste equivalente cobre status. Nenhum processo foi iniciado contra a base persistente do piloto.

Limite de ciclo de vida: o estado incerto e snapshot de confirmação residem em memória enquanto o aplicativo permanece aberto; não são persistidos entre reinícios, e rascunhos de formulário não são recuperados após fechar/encerrar. Após fechar durante ou depois de uma confirmação incerta, a próxima sessão não repete o comando; o usuário deve consultar a venda antes de uma nova ação. Não há garantia de rollback nem recuperação automática de contexto.

Na tarefa 5.1, o shell mostra em todas as rotas um aviso persistente e nomeado por heading: “Piloto desktop — somente dados fictícios”, “Piloto não homologado para operação”, com persistência SQLite local e proibição explícita de vendas/pagamentos reais. A barra superior diferencia “Piloto desktop · persistência local”; Configurações repete os limites. O aviso é condicionado a `EXECUCAO_EM_TAURI`, cujo padrão é falso e só é substituído pelo provider desktop; modo local web conserva identidade/textos atuais. Startup continua anunciando validação, falha permanece bloqueante sem router/fallback demonstrativo, e dados vazios seguem os estados das fontes/rotas sem preenchimento ilustrativo. O smoke no WebView2 encontrou também o subtítulo de página “Vendas em Aberto · Demonstração” ainda aplicado aos cabeçalhos locais; `Cabecalho` agora usa a mesma identificação desktop somente quando o token Tauri é verdadeiro, sem alterar o build web.

Verificação 5.1: `app.spec.ts` passou 10 testes; novos casos verificam anúncio e persistência do aviso no startup/erro, alternância claro/escuro, ausência do aviso no modo local web, rotas após sessão pronta e texto em Configurações. Teste do `Cabecalho` verifica a identidade desktop. `listas-vendas.spec.ts` já cobre coleções vazias/resumos zero sem dados ilustrativos; `visao-geral.spec.ts` cobre carregamento sem apresentar zeros/listas antes da resposta. Smoke nativo Release confirmou aviso global, identificação desktop em detalhe e estado vazio real da API. `npm run verify:desktop-compositions` passou para demo, local e desktop: IPC/Tauri continuam ausentes em demo/local e presentes somente no bundle desktop; CSP/estilos externos e 7 imagens locais continuam verificados. O DOM do WebView2 foi automatizado; não representa inspeção visual completa/medição de contraste, ainda pendente na tarefa 5.4.

Na tarefa 5.2, a composição `provedores-fonte-vendas.desktop.ts` usa `HashLocationStrategy` exclusivamente no desktop. O Router mantém links internos nos segmentos existentes; URLs são publicadas como `#/...`, de modo que abrir/recarregar uma rota não pede um caminho de rota como arquivo ao protocolo de assets. Builds demo/local continuam com strategy padrão e seus URLs existentes. Testes unitários da composição cobrem URL fragmentada para Configurações e round-trip de detalhe com ID contendo espaço, `/`, `?`, `&` e `%`.

O primeiro smoke nativo revelou `asset not found: index.html`: o Angular 22 grava os assets em `dist/vendas-em-aberto-desktop/browser`, mas `frontendDist` apontava para a pasta pai. Corrigido `desktop/src-tauri/tauri.conf.json` para a pasta `browser/`. O Release Tauri recompilado abriu em `http://tauri.localhost/` no WebView2 instalado, carregou as rotas lazy e usou somente assets locais. Execução: `npm run tauri -- build --no-bundle`; binário `desktop/target/release/vendas-em-aberto-desktop.exe`; SHA-256 `1C3797BBD37B163EE40D63022C1CBD46A0A42D55CE5169E062A83ACC32DF96DD`. Ambiente observado: Windows 11 Home x64, build 26200; WebView2 Runtime 158.0.4370.33.

No smoke nativo final, `LOCALAPPDATA` foi direcionado a `C:\Users\Thiago\AppData\Local\Temp\opencode\desktop-smoke-final-05568e2346cb4a1bbf5af443feee6dcd`, não à pasta persistente normal; o diretório piloto temporário continha `vendas.sqlite` (200.704 bytes) e lease. O app abriu o estado vazio real da API, cadastrou uma venda com dados sintéticos, abriu seu detalhe, recarregou a mesma URL e manteve a mesma identidade persistida. Uma URL `#/vendas/rota%2Freservada%20%25` resolveu o detalhe pelo Router/IPC e retornou “Venda não encontrada” (não erro de asset); após reload, a rota e resposta permaneceram válidas. Captura sintética local: `C:\Users\Thiago\AppData\Local\Temp\opencode\desktop-smoke-final-detail.png`. O processo foi encerrado normalmente e a base persistente real `%LOCALAPPDATA%\VendasEmAberto-PilotoDesktop` não foi criada.

A validação foi feita no executável Release Tauri com frontend/recursos de produção, não no instalador NSIS; geração/instalação e ciclo do instalador continuam nas tarefas 6/7. Isso não substitui VM limpa nem a matriz completa de distribuição.

Na tarefa 5.3, `App` intercepta o evento nativo de fechamento somente quando `ControleConfirmacoes` está em `enviando`. O diálogo HTML modal oferece “Continuar aguardando” ou “Sair sem reenviar”; cancelar conserva a única confirmação e restaura o foco ao elemento anterior. Confirmar destrói apenas a janela/processos próprios, sem nova chamada comercial. O adaptador Tauri é fornecido exclusivamente pela composição desktop; o modo web continua sem API de janela/IPC. A capability adiciona somente `core:window:allow-destroy`, sem permissões genéricas.

A orientação permanente do piloto agora informa que, após fechamento durante envio sem resposta, deve-se conferir vendas/pagamentos persistidos antes de tentar novamente; rascunhos e bloqueios em memória não são recuperados. Verificações automatizadas: Angular 599 testes/50 arquivos aprovados, incluindo comando `NEVER` para simular envio pendente, prevenção do fechamento, cancelamento via evento `cancel`, foco restaurado, permanência em `enviando` e saída confirmada sem segunda chamada comercial; Rust 35 testes aprovados/1 ignorado; `npm run verify:desktop-compositions` confirmou API Tauri ausente em demo/local e presente somente no desktop. `npm run tauri -- build --no-bundle` compilou Release, e o executável abriu em WebView2 com aviso e aviso de reabertura, usando `LOCALAPPDATA` temporário.

**Validação nativa restante da 5.3:** ainda não foi simulada no WebView2 uma saída por teclado durante operação pendente nem confirmado o fechamento pelo diálogo com chamada comercial real bloqueada. O teste Angular verifica evento e fluxo, mas não substitui essa interação nativa; manter 5.3 aberta até validar os dois caminhos no runtime sem dados reais. A base usada no smoke de startup permaneceu sob `C:\Users\Thiago\AppData\Local\Temp\opencode\desktop-close-smoke-690c4d50817046f1a4c625a4f6c1de90`; a pasta persistente real não foi usada.

## Implementação do bloqueio de manutenção — 02/12/2026

Para atender DEC-053/CA-101, o app agora adquire o mutex nomeado
`Local\VendasEmAbertoPilotoMaintenance` antes de criar a janela e mantém o handle
durante o event loop. Os hooks NSIS `PREINSTALL` e `PREUNINSTALL` usam `OpenMutexW`
para detectar o mutex aberto: setup/atualização/desinstalação devem ser recusados com
orientação para fechar o app, sem encerrar processos. Erros de consulta diferentes de
mutex inexistente também abortam por segurança. Os dados continuam sob o diretório
privado em `%LOCALAPPDATA%`, fora do diretório de binários.

Os testes Rust passaram em 02/12: 38 aprovados, 0 falhas e 1 fixture ignorada; incluem
exclusão/liberação do mutex, correspondência do nome app/hook e verificações estáticas
da configuração NSIS. Isso não executa o aplicativo nem substitui a interação com o
setup. A instalação e os caminhos de manutenção continuam pendentes para os testes
desktop em ambiente descartável.

O roteiro `desktop/TESTE-MAQUINA-LIMPA.md` agora descreve o ciclo aberto/fechado de
setup, atualização, desinstalação e reabertura com dados sintéticos. As etapas são
planejadas e ainda não foram executadas.

### Candidato NSIS atualizado — 02/12/2026

#### Candidato inicial da rodada (substituído)

O primeiro link Release falhou porque a pasta extraída do cache `aws-lc-sys 0.47.0`
estava sem os objetos NASM que existem no `.crate` já cacheado. Os arquivos foram
restaurados da mesma versão e o build foi repetido com `AWS_LC_SYS_PREBUILT_NASM=1`;
então `npm --prefix desktop run tauri -- build --bundles nsis` concluiu, gerando o
executável Release e o setup.

- Arquivo: `desktop/target/release/bundle/nsis/Vendas em Aberto Piloto Desktop_0.1.0_x64-setup.exe`.
- Tamanho: 345.101.013 bytes (329,11 MiB).
- SHA-256: `25096A64E670021495A4D45A50F301A767726E1DEDE37AD29EFF4A4F0A055701`.
- Assinatura: `NotSigned`, conforme decisão do piloto.
- Auditoria estática de `desktop/target/release/nsis/x64/installer.nsi`: inclui
  `windows/hooks.nsh`, declara chamadas aos hooks preinstall/preuninstall, contém 361
  entradas da API e 223 do Importador e referencia o instalador offline WebView2.
- Auditoria de expansão NSIS em cópia temporária do diretório gerado: omitidas apenas
  as instruções de plugin `nsis_tauri_utils` que `/PPO` não executa, a expansão mostrou
  `PilotoPreflightBeforeReinstallPage` chamado ao final de `.onGUIInit`, antes das
  páginas; confirmou ainda os blocos `OpenMutexW`/Restart Manager nos hooks. A
  compilação NSIS normal do candidato passou sem essa substituição.
- O arquivo anterior, SHA-256 `B7DD72141297CC356BB7380F3A1F79C8B85AA38622E26A6B1354A01F976197A1`,
  foi substituído após a auditoria detectar que o template podia chamar o desinstalador
  anterior antes de `PREINSTALL`. A versão atual também faz preflight no callback GUI
  antes da página de reinstalação e usa Restart Manager como fallback para instalações
  antigas sem mutex; repete a checagem em `PREINSTALL`/`PREUNINSTALL`.

Build e inspeção estática não comprovam execução dos hooks. A instalação, bloqueio com
app aberto, atualização/desinstalação e preservação dos dados permanecem pendentes;
o usuário posteriormente relatou que o preflight de uma atualização abortou antes das
páginas mesmo com o app fechado, sem distinguir abertura normal de elevada.

#### Candidato com diagnóstico do preflight — 02/12/2026

Para a próxima tentativa, os hooks mantêm o bloqueio fail-closed e mostram qual etapa
falhou: `OpenMutexW` informa o código Win32; as falhas de início, registro ou consulta
do Restart Manager são identificadas separadamente, com o código de retorno disponível.
O teste Rust estático direcionado passou (1 aprovado); `openspec validate desktop
--strict` passou; o bundle Angular desktop e `npm --prefix desktop run tauri -- build
--bundles nsis` foram concluídos.

- Tamanho: 345.128.205 bytes (329,14 MiB).
- SHA-256: `0836B6FE8E453C5DA563FCC4941EBF8EF9F461F6C6695793FEA001C6DA68A0D9`.
- Assinatura: `NotSigned`.
- A cópia em `%USERPROFILE%\Desktop` foi verificada com o mesmo SHA-256.

Ainda não foi repetida a atualização em runtime; a mensagem detalhada/código e a
causa do bloqueio permanecem pendentes. Não ignorar o alerta nem contornar a proteção.

#### Candidato com captura imediata do erro do mutex — 02/12/2026

O usuário informou que o preflight exibiu erro Win32 80 ao consultar o mutex, antes
das páginas, mesmo com o app fechado. Como o retorno esperado de `OpenMutexW` quando
o objeto não existe é erro 2, a consulta separada a `GetLastError` era suspeita: o
System Plugin pode alterar o último erro entre chamadas. O hook agora usa a opção
`?e` para capturar o código imediatamente no retorno da chamada, sem alterar o
comportamento fail-closed. A compilação Rust incluiu o teste estático direcionado
(1 aprovado) e o bundle NSIS foi regenerado com sucesso.

- Tamanho: 345.111.296 bytes (329,12 MiB).
- SHA-256: `BF476D676C78688078C8ADD5E3986BC53B7E4FF180A1DDD174365C4EC3A82EFE`.
- Assinatura: `NotSigned`; cópia em Área de Trabalho conferida pelo mesmo hash.
- A atualização por este candidato ainda não foi executada. A eficácia da correção
  e o ciclo de manutenção continuam pendentes; não contorne o bloqueio.

#### Candidato com backend sem console e skeleton — 02/12/2026

Após as alterações de RF-DESK-064/065, `npm --prefix desktop run tauri -- build
--bundles nsis` passou em Windows x64 com Rust 1.100.1 e
`AWS_LC_SYS_PREBUILT_NASM=1`. O build Angular de produção desktop e o executável Tauri
Release foram regenerados antes do bundle. O candidato é:

- `desktop/target/release/bundle/nsis/Vendas em Aberto Piloto Desktop_0.1.0_x64-setup.exe`
- Tamanho: 345.112.460 bytes (329,12 MiB).
- SHA-256: `28B07B4E66D19B3E08E5356E4A2DAD6DDE3CB108F3470A0664E074B18D4893C5`.
- Assinatura Authenticode: `NotSigned`, conforme previsto para o piloto.
- Cópia para teste: `%USERPROFILE%\Desktop\Vendas em Aberto Piloto Desktop_0.1.0_x64-setup-console-skeleton-20261202.exe`; hash e tamanho da cópia foram conferidos após a cópia.

As verificações automatizadas associadas passaram: suíte Rust Windows x64 (39
aprovados, 1 fixture ignorada), suíte Angular (613 aprovados), teste direcionado da
Visão Geral (5 aprovados), `npm run verify:desktop-compositions`, `cargo fmt --check`,
`openspec validate desktop --strict` e `git diff --check`. O teste de Job Object
confirmou que um processo filho permanece funcional sem console visível e com I/O
redirecionado. Isso não equivale a testar o instalador: instalação, abertura do
candidato, skeleton no WebView2 empacotado e ciclo de manutenção ainda precisam de
validação runtime conforme `TESTE-MAQUINA-LIMPA.md`.

## Evidências nativas complementares — 01/12/2026

Rodada executada no Release Tauri do workspace, sem instalador NSIS, com dados
sintéticos. `LOCALAPPDATA` apontou para
`%LOCALAPPDATA%\Temp\opencode\desktop-native-verify-20261201\LocalAppData`; nas
rodadas finais, `WEBVIEW2_USER_DATA_FOLDER` também isolou o perfil em diretório
temporário. O host era Windows 11 Home x64 build 26200 com WebView2 158.0.4370.45;
portanto, não é máquina limpa nem evidência de instalação do setup. A pasta persistente
usual do piloto e dados reais não foram usados.

O fluxo nativo WebView2→IPC→API→SQLite iniciou vazio e criou a venda sintética
`8f979e16d2204a1b9b941761b064a8df`, base de 10.000 centavos em três parcelas de
3.334/3.333/3.333. Foram exercitados edição do cliente, baixa, correção do primeiro
recebimento, busca e relatório. Ao recarregar durante a primeira resposta pendente, a
interface conservou a orientação de não repetir; após restart, a consulta IPC confirmou
um único recebimento nessa parcela. Completadas as três baixas, consulta IPC retornou
revisão 8, total-base e total recebido de 10.000 centavos, saldo zero, três IDs de
parcelas e três recebimentos. Uma alteração concorrente de status avançou a revisão;
confirmação com revisão obsoleta exibiu conflito sem reaplicar a operação. A
reativação final deixou status Ativo/revisão 10. Após fechamento normal, `backup` e
`restaurar` pelo Importador retornaram código 0; a restauração preservou os dados e
criou salvaguarda. A reabertura confirmou novamente a venda e seus recebimentos.
Não foi exercitada paginação com múltiplas páginas/resultados.

No mesmo sandbox, uma segunda abertura durante uso encerrou o processo secundário e
manteve somente um app/API, sem backup adicional. A morte forçada do processo Tauri
encerrou o filho API; o restart subsequente manteve os dados. Backup enquanto a API
estava ativa foi recusado pelo Importador com código 3, sem criar destino; com o app
fechado, backup/restauração foram bem-sucedidos. Isso não cobre listener alheio, queda
isolada do filho ou ciclo de manutenção NSIS.

Inspeção WebView2: janela 1366×768, documento sem overflow horizontal; viewport
responsivo emulado 390×844 mediu `scrollWidth` de 375 px. Capturas locais sintéticas
foram gravadas sob
`%LOCALAPPDATA%\Temp\opencode\desktop-native-verify-20261201\` (`native-1366-dark.png`,
`native-390.png` e `native-accessibility-results.json`). Tema claro/escuro foi
alternado; Tab alcançou link de navegação com outline sólido de 2,4 px. O atalho de
zoom observado no viewport emulado alterou DPR apenas para 1,25, não comprovando zoom
nativo de 200%. Contraste completo, todos os modais/anúncios e zoom 200% permanecem
pendentes.

A automação do host não conseguiu enviar Alt+F4 ao HWND no estado de comando pendente.
As tentativas de fechamento por mensagens WM_CLOSE/SC_CLOSE encerraram a janela e não
foram aceitas como substituto de teclado real. Logo, cancelar/confirmar saída e foco
restaurado durante operação nativa pendente continuam sem evidência; a tarefa 5.3
permanece aberta. A matriz de máquina limpa continua pendente conforme autorização
registrada em PRD/TDD/tasks; essa autorização não satisfaz CA-095 nem conclui 7.2.
