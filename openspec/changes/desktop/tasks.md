# Tasks

Planejamento baseado em PRD/RF-056–063/RNF-013–015/CA-095–103 e TDD/DEC-047/048.
O checklist registra o progresso verificado da Change. A implementação foi
autorizada pelo pedido explícito de apply; tarefas continuam pendentes até suas
verificações aplicáveis serem concluídas. Detalhes estão em `design.md` e as
decisões de produto foram confirmadas no Harness.

Cada funcionalidade deve incluir seus testes, documentação, evidências e atualização
destas tarefas no próprio commit, seguindo `AGENTS.md`. Não acumular funcionalidades
independentes em um commit final. Evidências usam somente sintéticos e processos próprios.

## 1. DESK-01 — Baseline e montagem autocontida

- [x] 1.1 Fixar versões compatíveis de Tauri 2/API/CLI, single-instance, cliente HTTP Rust, bindings Windows e toolchain/MSRV em `desktop/` e lockfiles; verificar resolução bloqueada, licenças/advisories disponíveis e compatibilidade com Angular/Node/.NET existentes, documentando versões/fontes sem alterar baselines incidentalmente.
- [x] 1.2 Criar estrutura Tauri e scripts Windows de publicação Release `win-x64` autocontida de API/Importador, sem trimming/NativeAOT, empacotando diretórios completos de publish como recursos; verificar execução dos EXEs publicados fora de `bin/obj` e inventário de runtime/DLLs/SQLite nativo/configurações, documentando layout e comandos reproduzíveis.
- [x] 1.3 Criar configuração Angular desktop otimizada com saída/provedores próprios e carregamento isolado da biblioteca Tauri; verificar builds desktop/demo/local, ausência de dependência IPC no bundle demo e preservação da configuração de produção/Pages, registrando evidência de composição (CA-102).
- [x] 1.4 Integrar `logoTCC.png` como fonte local da identidade: mover a fonte para `frontend/public/imgs/`, gerar favicon quadrado transparente e ícone Tauri Windows sem recorte, atualizar o index/script de ícones e verificar referências nos builds web/local/desktop (RF-063/CA-103). Fonte RGBA 1448×1086; favicon RGBA 512×512; Tauri CLI 2.13.0 regenerou `icon.ico`; `npm run verify:desktop-compositions` confirmou os três builds e ausência de Tauri em demo/local; Release compilou e recurso do executável extraído em 32×32. Evidências/limites em `desktop/BUILD.md`.

## 2. DESK-02 — Supervisão opt-in e ciclo de vida

Depende de DESK-01; contrato do canal precisa existir antes de integrar ponte/supervisor.

- [x] 2.1 Adicionar protocolo versionado desktop opt-in à API para prontidão após preparação + `ApplicationStarted`, encerramento por stdin privado e EOF; verificar testes backend de ativação inválida, nonce/versão, ausência de prontidão prematura, liberação do lease e regressão API-only, documentando contrato sem valores sensíveis (CA-096/100).
- [x] 2.2 Implementar supervisor nativo com resolução de EXE por recurso absoluto, segredo efêmero somente no ambiente do backend, configuração herdada neutralizada, destino exclusivo e porta 5070; verificar testes Windows com configuração hostil, segredo ausente de logs/args/respostas e API restrita a loopback, documentando limites da ameaça local (CA-096/097/099).
- [x] 2.3 Implementar handshake do filho vivo e consulta autenticada de sessão somente após marcador, prazo de 30s e invalidação por morte do backend; verificar filho lento/encerrado, marcador inválido e listener alheio que responde Healthy, provando que não recebe Bearer e permanece intocado (CA-096).
- [x] 2.4 Implementar instância única por usuário antes de backup/spawn e foco da janela existente; verificar duas aberturas simultâneas durante startup e em uso, com um único backend e sem segunda preparação/backup, documentando comportamento (CA-100).
- [x] 2.5 Implementar Job Object kill-on-close, criação suspensa/associação/retomada e handles não herdáveis para filhos próprios; verificar término abrupto do pai antes/depois do spawn, falha de associação e encerramento gracioso com limite de 10s, sem processos órfãos nem encerramento de processo alheio (CA-100).
- [x] 2.6 Implementar estado nativo de erro/encerramento, sem restart/retry automático; verificar queda do backend durante consulta/comando, bloqueio de encaminhamentos e reabertura com recursos liberados, documentando ausência de garantia de rollback (CA-096/100). A queda durante consulta HTTP, o bloqueio subsequente e a liberação/reabertura da porta foram verificados com backend sintético próprio; comando comercial em voo permanece fora deste escopo, pois a ponte IPC será implementada em tarefas posteriores.

## 3. DESK-02 — Isolamento e salvaguarda pré-startup

Depende de publicação da ferramenta e supervisor; usar os serviços SQLite existentes.

- [x] 3.1 Resolver/criar somente a pasta exclusiva do piloto e banco vazio sem seed, recusando seleção livre de banco/importação; verificar primeiro uso e reinício com sintéticos, mantendo banco padrão/avaliação intocados e mesmas identidades/revisão persistidas (CA-099). O host API existente foi verificado em diretório temporário descartável; nenhum backend foi iniciado contra dados persistentes do piloto antes da tarefa 3.2.
- [x] 3.2 Orquestrar `backup` empacotado antes de cada abertura de banco existente para destino novo em `backups/`, liberando host somente após verificação; verificar WAL, lease ocupado, disco/destino indisponível, arquivo corrompido e schema futuro sem migration/reset após falha, documentando retenção manual e consumo de disco (CA-101). CLI, fonte, host/API e regressão Tauri foram verificados somente com subprocessos e bases descartáveis; indisponibilidade coberta por diretório de destino ocupado, não por falta física de espaço. O aplicativo não foi lançado contra o `%LOCALAPPDATA%` persistente do usuário.
- [x] 3.3 Exercitar recuperação offline pela CLI autocontida com confirmação/salvaguarda, incluindo recusa com API ativa, backup inválido e destino sem confirmação; verificar reabertura com IDs/valores/revisão preservados e registrar comandos reais no runbook sem SDK, sem adicionar manutenção genérica ao IPC (CA-101). A CLI autocontida foi exercitada em bancos descartáveis; os testes da restauração verificam preservação de IDs/revisão. O runbook descreve localização instalada e interrompe o procedimento se o Importador não for único; instalador em máquina limpa não foi testado.

## 4. DESK-03 — Ponte e transporte contratual

Pode desenvolver testes unitários após DESK-01; integração depende dos grupos 2/3.

- [x] 4.1 Definir enum fechado de operações e envelopes IPC de status/corpo textual, mapear no Rust somente métodos/rotas de sessão/negócio existentes; verificar allowlist, parâmetros/query/IDs reservados, recusa de URL/porta/header/caminho/comando arbitrário antes de I/O e ausência de transformação financeira, documentando matriz IPC→API (CA-097/098). O mapeador puro foi testado para as 12 rotas e recusas; a matriz está em `desktop/IPC.md`, sem implementação HTTP, reservada à tarefa 4.2.
- [x] 4.2 Implementar cliente HTTP nativo autenticado ligado à sessão pronta, sem proxy de sistema, redirect ou retry; verificar redirects, filho morto, timeout/perda antes e depois do encaminhamento e erros contratuais, provando envio único e ausência de credencial em envelopes/logs (CA-097/098). A suíte Rust completa passou: redirect não seguido, gate sem I/O para processo morto, timeout e resposta perdida após envio sem retry. Status/corpo HTTP permanecem textuais; não há log de credencial.
- [x] 4.3 Restringir comandos próprios via AppManifest/capabilities à webview principal local, bloquear navegação remota e configurar CSP mínima; verificar recusa por janela/origem não autorizada, ausência de plugins shell/http/filesystem genéricos e uso real dos assets/estilos Angular sem desabilitar CSP (CA-097). Tauri AppManifest/capability e testes de origem passaram; `npm run build:desktop` e `npm run verify:desktop-compositions` passaram após desativar apenas critical CSS inline. A verificação confirmou CSS externo e 7 assets locais sem `<style>`/script inline no index. WebView2 e instalador não foram abertos/testados; essa limitação está registrada em `desktop/BUILD.md` e não é alegada como evidência runtime.
- [x] 4.4 Implementar HttpBackend desktop com `HttpResponse`/`HttpErrorResponse` e composição reutilizando `FonteVendasHttp`/`SessaoHttp`; verificar testes Angular de JSON inválido, Problem Details/status, revisão acima de 2^53, datas/centavos/IDs, conflito e semântica de unsubscribe sem rollback, mantendo testes web existentes (CA-098/102). O backend desktop e o mapeamento das 12 operações passaram 8 testes focados; suíte Angular total: 590 aprovados/48 arquivos. O teste de composição confirmou que apenas o bundle desktop inclui IPC/Tauri.
- [x] 4.5 Integrar confirmação única e acompanhamento global através do transporte IPC; verificar navegação durante envio, resposta perdida após commit real sintético, bloqueio/conferência explícita e falha de leitura após sucesso sem reenvio, documentando limites de rascunho em memória (CA-098). A integração Angular comprovou estado incerto/bloqueio/leitura pelo IPC sem replay; a regressão UI navegando durante envio passou 6 testes. Um teste ASP.NET Core com SQLite temporário confirmou commit real de baixa após descartar a resposta: revisão/centavos avançaram uma vez e há um único recebimento. Estado de confirmação e rascunhos em memória não sobrevivem ao fechamento, conforme documentado em `desktop/BUILD.md`.

## 5. DESK-03 — Interface empacotada e acessibilidade

- [x] 5.1 Integrar aviso persistente de piloto/dados fictícios/persistência em todas as rotas e Configurações, com estados de startup/erro/vazio reais; verificar ambos os temas, anúncios e ausência de fallback demonstrativo diante de falha, documentando textos e diferença em relação ao modo web (CA-096/099). `app.spec.ts`: 10 testes aprovados, incluindo aviso durante startup/falha, sem fallback, alternância claro/escuro, rotas/Configurações e ausência do aviso no modo local web. Testes de lista/vista geral existentes cobrem estados vazios/carregamento sem dados ilustrativos. O `Cabecalho` também identifica desktop somente no Tauri; smoke nativo confirmou o aviso e vazio real. Composições demo/local/desktop passaram; limites de inspeção visual integral estão em `desktop/BUILD.md`.
- [x] 5.2 Ajustar somente o roteamento desktop para assets locais/reload e testar links internos, detalhes com ID reservado e recarga no WebView2 empacotado; verificar que rotas da demonstração/local não mudaram e registrar evidência no runbook (CA-099/102). `frontendDist` aponta para `browser/`; Release Tauri abriu no WebView2 158.0.4370.33 em Windows 11 build 26200. Smoke com `LOCALAPPDATA` temporário cadastrou venda sintética, recarregou detalhe mantendo a identidade e carregou/recarregou rota com ID contendo `/` e `%`, sem erro de assets. Composições web/local não usam hash; ambiente, SHA-256 do exe e limite de não ser instalador NSIS estão em `desktop/BUILD.md`.
- [ ] 5.3 Implementar confirmação acessível de saída durante comando pendente e orientação de conferência na reabertura; verificar cancelar/confirmar por teclado, foco restaurado, pagamento não reenviado e ausência de promessa de rollback (CA-100). Implementação e regressão Angular (599 testes), Rust (35 aprovados/1 ignorado), composições e build Release passaram; smoke nativo confirmou startup/orientação com dados temporários. Cancelar/confirmar por teclado durante operação pendente ainda não foi exercitado no WebView2 com escrita nativa bloqueada; pendência registrada em `desktop/BUILD.md`.
- [ ] 5.4 Verificar layout, foco, teclado, modais, contraste e anúncios nos temas claro/escuro em 1366×768 e 390×844, com zoom nativo 200% no WebView2; registrar ambiente, capturas sintéticas e limitações de automação sem confundir relato manual com medição automatizada.

## 6. DESK-04 — Instalador e manutenção

Depende da integração funcional dos grupos 2–5.

- [ ] 6.1 Configurar NSIS por usuário, identidade/versão próprias, atalho, recursos completos e WebView2 offlineInstaller, sem assinatura/updater; gerar candidato e verificar conteúdo/dependências/licenças/checksum, documentando preparação Windows e avisos esperados sem orientar desativar proteções (CA-095/102).
- [ ] 6.2 Implementar/verificar bloqueio de manutenção com aplicativo aberto e preservação da pasta de dados/backups em reinstalação, atualização manual e desinstalação; testar ciclo com base sintética e IDs/revisão antes/depois, schema futuro recusado sem downgrade e ausência de migration pelo instalador (CA-101).
- [ ] 6.3 Consolidar runbook privado de instalação, uso somente sintético, falhas de startup/porta, shutdown, backup/restauração pela ferramenta instalada e reinstalação; executar os passos num candidato instalado sem SDK, registrando resultados e limites de assinatura/retenção/compatibilidade (CA-095/100/101/102).

## 7. DESK-05 — Aceitação integrada do candidato

Verificações sistêmicas; não substituem testes/docs de cada funcionalidade acima.

- [ ] 7.1 Executar fluxo nativo WebView2→IPC→API→SQLite reais com cadastro, edição de cliente/status, pagamento/correção, busca/paginação e relatório; conferir pelo backend IDs, centavos e revisão após reload/reinício, incluindo vazio/conflito/resposta perdida após commit, registrando evidência sintética vinculada ao checksum (CA-098/099). O usuário relatou que o aplicativo abriu e persistiu dados sintéticos em sua máquina; o agente não reproduziu/inspecionou o teste e não recebeu versão/checksum, build do Windows ou roteiro. Esse smoke reportado não cobre a matriz desta tarefa.
- [ ] 7.2 Executar matriz em VM Windows 11 x64 limpa, sem Node/Rust/SDK/runtime .NET, desconectada, cobrindo WebView2 presente e ausente; verificar instalação, atalho, fluxo básico e uso offline, registrar build do SO/WebView2, permissões/prompt reais e checksum. Sem VM, manter tarefa pendente e informar bloqueio (CA-095).
- [ ] 7.3 Executar no candidato instalado matriz de listener alheio, duas aberturas, queda do filho, morte abrupta do pai, confirmação de saída, backup/restauração e reinstalação/desinstalação; verificar ausência de órfãos e preservação de dados sem retry/restauração automática, registrando resultados por cenário (CA-096/100/101).
- [x] 7.4 Executar regressões backend/frontend/proxy/Playwright existentes, builds demo/local e desktop, verificações de formatação/análise Rust/.NET/TypeScript aplicáveis e auditoria de bundle/logs/recursos para segredo/dados reais; registrar comandos/resultados reais e matriz CA-095–102 em PRD/TDD/evidências, sem alegar testes não executados (CA-097/102). Backend: 563 aprovados/3 ignorados; Angular 599/599; Playwright web 160/160; Playwright local 32/32; proxy 2/2; Rust 35 aprovados/1 ignorado; Prettier, `cargo fmt`, formatação .NET direcionada aos arquivos da Change e build Release da API passaram. Builds demo/local/desktop, Release Tauri e inspeção estática do bundle passaram. Execução concorrente inicial teve timeouts/startup; todas as suítes foram repetidas isolada/sequencialmente e passaram. `dotnet format` global ainda falha por CHARSET/IDE0005 em arquivos de planilhas fora do escopo. Evidências e matriz parcial CA-095–103 em PRD/TDD/`desktop/BUILD.md`; navegador não substitui WebView2/VM clean.
- [ ] 7.5 Revisar coerência e rastreabilidade de PRD/TDD/proposta/specs/tasks, executar `openspec validate desktop --strict` e `git diff --check`, conferir todas as tarefas/evidências contra o candidato exato e registrar limitações sem declarar homologação operacional; se qualquer verificação obrigatória estiver pendente, manter Change aberta.

## Workflow follow-up

- Somente após novo pedido de apply e conclusão integral das tarefas/verificações:
  sincronizar deltas e arquivar automaticamente pelo fluxo de archive, conferindo
  o resultado e incluindo a Change arquivada na mesma feature branch.
- Abrir um único PR de `feature/desktop` para `main` com o template do repositório,
  referências de PRD/TDD/SDD, escopo, evidências e limitações; não abrir PR antecipado
  de planejamento ou por funcionalidade.
- Merge depende de autorização explícita e verificações/revisão exigidas. Conferir
  estado do PR e presença na main antes de alegar integração concluída.
