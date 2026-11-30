# Tasks

**Apply autorizado e em andamento.** Referências:
PRD/FON-049/050/RF-044–050/RN-027–031/CA-079–087, TDD/DEC-045 e `design.md`.
Registrar evidências verificáveis junto às tarefas concluídas; usar somente fixtures sintéticas e
temporários próprios. Não preencher cópia real nem executar carga real.

Manter esta Change na mesma feature branch. Cada funcionalidade coerente deve ter
commit próprio com seus testes, documentação e atualização destas tarefas, após
verificação aplicável. Planejamento/documentação independentes têm commits próprios.
Não abrir PR nem arquivar por ter concluído apenas parte das funcionalidades.

## 1. IMP-01 — Contrato, modelo vazio e leitura padronizada

- [x] 1.1 Adicionar console `VendasEmAberto.Importador` net10.0 à solução e referência OpenXML 3.5.1 somente na Infraestrutura; verificar restore normal/locked, build Release e auditoria de dependências/licenças, registrar resultados sem mudar a baseline por conveniência. Evidências: restore `dotnet restore VendasEmAberto.slnx --locked-mode`; build Release da solução isolado em `%LOCALAPPDATA%\Temp\opencode\importacao-planilha-build` (7 projetos, 0 avisos/erros); auditoria `dotnet list ... package --vulnerable --include-transitive` sem vulnerabilidades reportadas; OpenXML 3.5.1, Framework 3.5.1 e System.IO.Packaging 10.0.2 com licença MIT nos nuspecs consultados.
- [x] 1.2 Documentar cabeçalhos/tipos exatos de Lote/Vendas/Parcelas/Recebimentos/Alocacoes/Origens e instruções de preparação manual das quatro abas; gerar `modelo` vazio sem sobrescrita e verificar round-trip sintético, versão/campos/textos de ID/CPF/telefone e preservação do original (CA-079). Evidências: `docs/planilha-loja/formato-importacao-v1.md`; `dotnet test ... --filter FullyQualifiedName~GeradorModeloPlanilhaImportacaoTests` (3/3 passaram, incluindo validação OpenXML, seis abas/cabeçalhos, round-trip de ID/CPF/telefone como texto com zeros à esquerda e bytes da origem sintética preservados); `dotnet format ... --verify-no-changes` passou; smoke do CLI criou modelo novo e recusou sobrescrita (exit 3).
- [x] 1.3 Implementar leitor read-only de células explícitas e validação estrutural; verificar testes sintéticos para shared/inline strings, números inteiros, zeros à esquerda, datas ISO, desconhecidos, cabeçalhos/versão inválidos, campos extras e ausência de modificação da fonte (CA-079). Evidências: leitor em `LeitorPlanilhaImportacaoV1` abre o pacote como read-only, exige as seis abas/cabeçalhos e versão exata, valida tipos/campos obrigatórios e mantém desconhecidos como null; `dotnet test ... --filter FullyQualifiedName~LeitorPlanilhaImportacaoV1Tests` (7/7 passaram) e regressão `FullyQualifiedName~Importacao` (10/10); build Release da Infraestrutura (0 avisos/erros); `dotnet format ... --verify-no-changes` passou. Fixtures cobrem shared/inline, números inteiros/fracionários, datas ISO/não ISO, IDs/CPF/telefone texto com zeros iniciais, opcionais desconhecidos, cabeçalho/versão incompatíveis, coluna extra e bytes-fonte inalterados.
- [x] 1.4 Implementar limites do parser e rejeição de fórmulas/macros/links externos/criptografia/mesclagens/pacotes inválidos; verificar testes de cada recusa e limites de DEC-045 sem executar conteúdo, truncar linhas ou expor dados/caminhos (CA-079). Evidências: preflight ZIP/XML sem extração, DTD proibido e `XmlResolver=null`; recusas cobertas por fixtures sintéticas de fórmula, parte de macro, relacionamento externo, assinatura Office criptografada, mesclagem, ZIP/XML malformado e DTD/entidade externa; limites 20 MiB comprimidos, 200 MiB descomprimidos reais, 100.000 linhas com conteúdo e 32.000 caracteres por célula, com erro integral. `dotnet test ... --filter FullyQualifiedName~Importacao` (20/20); build Release da Infraestrutura (0 avisos/erros); `dotnet format ... --verify-no-changes` passou. Diagnósticos sintéticos não incluem caminho nem valor de célula.
- [x] 1.5 Implementar validação de chaves/vínculos/origens e totais declarados por aba/estado/global; verificar fixtures de reinício PC, homônimos, duplicatas conferidas/não resolvidas, origens omitidas, classificação Encerrados/Prejuízo e evidência textual divergente (CA-080/084); atualizar instruções com diagnósticos sintéticos. Evidências: `ValidadorSemanticoPlanilhaImportacaoV1` valida IDs/referências, inclusões canônicas e duplicatas, coordenadas/contagens de origem, totais nos sete escopos, vínculos de recebimentos/alocações, datas dentro do período, entrada exclusiva da parcela 1, classificação e situação contra alocação/referência. Fixtures somente sintéticas cobrem homônimos com reinício de parcela, referências cruzadas/abas físicas distintas, duplicata válida/inválida, inclusão ausente/duplicada, divergência de totais/contagem, Encerrados/Prejuízo, alocação e situação divergentes, entrada/data e valores recebidos fora do período. `dotnet test ... --filter FullyQualifiedName~Importacao` (31/31); build Release da Infraestrutura (0 avisos/erros); `dotnet format ... --verify-no-changes` passou; `openspec validate importacao-planilha --strict` válido. `docs/planilha-loja/formato-importacao-v1.md` inclui exemplos sanitizados de diagnósticos e ressalva que não há CLI de prévia/carga.
- [ ] 1.6 Implementar canonicalização/digest e prévia imutável com referência, lote, contagens/totais e erros/avisos; verificar que reempacotar XLSX preserva digest, mudar qualquer dado semântico o altera e validar/prévia não criam/migram/alteram banco (CA-079/085); documentar a conferência humana não substituída pelo parser.

## 2. IMP-02 — Domínio legado e projeções

- [ ] 2.1 Introduzir proveniência persistível e criação/reconstrução cadastral legada com CPF/telefone null; verificar unitários de contatos ausentes/válidos/inválidos, preservação e complemento sem remoção de conhecido, enquanto cadastro nativo incompleto continua rejeitado (CA-081); documentar a exceção restrita.
- [ ] 2.2 Implementar reconstrução legada com bases/vencimentos históricos e posições pagas explícitas; verificar numeração/IDs únicos, datas-base obrigatórias, entrada PC 1 e total-base reconciliado, incluindo calendário irregular, quitadas e histórico pago fora do prefixo, sem mudar geração nativa (CA-080/081).
- [ ] 2.3 Implementar recebimentos importados com valor obrigatório, data/forma nullable e origem histórica distinta; verificar base 10.000/recebido 11.000, entrada sem data/forma, alocações integrais, acréscimos, ausência de valor, parcial e dupla liquidação, sem sentinelas (CA-082).
- [ ] 2.4 Preservar baixa/correção nativas completas e elegibilidade da primeira pendente em venda importada; verificar unitários de nova baixa/correção, data/forma inválidas e rejeição de correção de recebimento importado/entrada, sem deslocar alvo nem alterar histórico (CA-087).
- [ ] 2.5 Adaptar projeções/relatório para recebimentos sem data separados, mantendo mês/período/série só datados; verificar oráculos literais para todos os status, forma desconhecida com data, entrada, RN-026 e mudança de mês/status, incluindo somas seguras e totais vazios (CA-082/083); documentar o significado não mensal.

## 3. IMP-03 — Schema e reidratação SQLite

- [ ] 3.1 Criar migration nova de proveniência/nulabilidade condicionada e registros de lote/origem, sem editar Inicial; verificar migration sobre schema Inicial sintético com dados e constraints/FKs/IDs/revisão preservados, além de schema vazio e futuro/alheio recusado (CA-081/084); registrar procedimento de backup antes do upgrade.
- [ ] 3.2 Atualizar inspeção de schema e leitor para reconstrução nativa/legada e validação de dados persistidos; verificar reabertura de calendário irregular, nulls autorizados, entrada/histórico, nativo completo em venda importada e recusa de nulabilidade/proveniência/enum corrompidos (CA-081/082).
- [ ] 3.3 Atualizar gravador comercial para preservar proveniência, IDs de origem e registro de lote após novos comandos; verificar SQLite real após edição/status/baixa/correção em bases mistas, sem perda de histórico ou alteração do lote (CA-085/087); documentar invariantes.

## 4. IMP-03 — Backup, lease e restauração

- [ ] 4.1 Implementar lease cooperativo por caminho normalizado compartilhado entre host e operações destrutivas CLI; verificar em processos próprios recusa com API ativa e liberação após encerramento/falha, mantendo loopback/segredo/portas e startup inválido sem banco criado (CA-084/086); documentar limites frente a ferramentas externas.
- [ ] 4.2 Implementar backup consistente para destino novo e verificação de integridade/FKs/schema/reabertura, inclusive schema antigo sem migração implícita; verificar testes SQLite com WAL e recusas de destino existente/igual à fonte, acesso negado e backup inválido impedindo carga (CA-086); documentar comandos/precondições.
- [ ] 4.3 Implementar restauração offline com salvaguarda do destino, candidato temporário verificado e publicação recuperável; verificar restauração de IDs/revisão/lote, lease ocupado, WAL/SHM, destino incompatível e falhas/interrupções de validação/substituição preservando backups/estado anterior (CA-086); documentar recuperação e confirmação própria.

## 5. IMP-03/04 — Lote atômico e CLI de aplicação

- [ ] 5.1 Implementar unidade de trabalho que confirme conjunto completo, mapeamento de IDs/proveniência e lote na mesma transação imediata; verificar carga sintética de quatro origens em banco vazio e reabertura em provider novo, com uma revisão confirmada e todos os totais conferidos (CA-084).
- [ ] 5.2 Implementar consulta e reconhecimento loteId/digest antes da exigência de banco vazio, sem mutação; verificar reempacotamento/reexecução, mesmo ID alterado, outro lote em banco populado e reconhecimento após pagamentos novos sem revertê-los ou avançar revisão (CA-085).
- [ ] 5.3 Cobrir revisão obsoleta e corrida entre consumidores, falha intermediária, cancelamento pré-commit e confirmação indeterminada; verificar SQLite real e doubles somente onde necessários, sem lote parcial, retry, restauração automática ou sucesso presumido (CA-084/085); registrar nível/limite das evidências.
- [ ] 5.4 Ligar comandos modelo/validar/previa/aplicar/consultar-lote/backup/restaurar, códigos de saída e confirmação explícita de digest/lote/destino/revisão; verificar testes de processo com arquivo sintético, destino ausente/relativo, conteúdo alterado após prévia, erro, já aplicado e indeterminado (CA-079/084–086).
- [ ] 5.5 Documentar runbook de preparação do banco vazio, backup antes de startup/migration, execução offline, consulta de lote e restauração; verificar cada comando documentado com temporários sintéticos e saída padrão sem dados/caminhos pessoais, diferenciando ferramenta pronta de carga real autorizada (CA-086/087).

## 6. IMP-05 — Aplicacao, HTTP e contrato coordenado

- [ ] 6.1 Propagar proveniência/nulabilidade e coleção/total sem data nos DTOs/mappers de Aplicacao sem entidades persistentes ou recálculo; verificar unitários de mapper/coleções defensivas e consultas SQLite de detalhe/coleção/painel/período/mês com mesma revisão/referência (CA-081–083).
- [ ] 6.2 Evoluir respostas `/api/v1` com proveniência e HistoricoImportado/nulls autorizados; verificar binding/serialização/mappers em testes HTTP reais e documentar mudança BREAKING coordenada, revisão textual grande, datas/IDs e centavos preservados (CA-081/082/087).
- [ ] 6.3 Ajustar edição cadastral para validar ausência conforme venda/proveniência após carga/revisão, preservando validação estrutural e no-op; verificar API de manutenção/complemento/remoção proibida, revisão antiga e flag extra de legado em cadastro rejeitado (CA-081/087).
- [ ] 6.4 Verificar proteções de endpoints e impossibilidade de corrigir histórico importado ou importar via HTTP; testes cobrem 401 antes do negócio, CORS desligado, loopback, no-store, erros privados, cadastro/baixa/correção completos e ausência de upload/rotas de carga (CA-087); atualizar documentação do contrato.

## 7. IMP-05 — Angular, formulários e consultas

- [ ] 7.1 Atualizar modelos/mappers wire estritos para proveniência, nulls autorizados, HistoricoImportado e seção sem data; verificar unitários de payload válido/inválido, nativo incompleto recusado, centavos/revisões/IDs e referências, sem casts/defaults enganadores; manter adaptador demo nativo com sem-data vazio (CA-081–083).
- [ ] 7.2 Adaptar listas/detalhe/busca para contatos desconhecidos e Paga com data/forma desconhecidas; verificar testes de componente de busca null-safe, cliente correto, contagens, legenda/origem e correção importada indisponível, mantendo paginação e próximos vencimentos (CA-081/087).
- [ ] 7.3 Adaptar edição cadastral legada para manter/completar ausências e bloquear remoção de conhecido, sem opção pública de legado; verificar validação/foco/rascunho/conflito e cadastro novo obrigatório nos dois temas (CA-081/087); documentar diferenças de edição.
- [ ] 7.4 Adicionar seção/total não mensais de recebimentos históricos sem data com link à venda e desconhecidos nas posições de cobrança; verificar componentes/E2E sintéticos em dois meses, todos os status, vazio, soma diária/mensal e independência da seção, sem limitar registros ou reverter dashboard atual (CA-082/083/087).
- [ ] 7.5 Atualizar avisos de Configurações/modo local sem afirmar base sempre sintética nem aprovação operacional; verificar componentes e E2E demo/local e estado de falha sem fallback, preservando referência, proteção do proxy e ausência de negócios/credenciais em storage browser (CA-087).
- [ ] 7.6 Verificar fluxo browser→API→SQLite de carga sintética previamente aplicada, consulta, edição permitida, primeira baixa pendente, correção nativa, reload/reinício e resposta perdida; conferir foco/teclado/contraste, temas e viewports 1366×768/390×844; documentar capturas sintéticas e limites de zoom/leitor de tela efetivamente verificados (CA-087).

## 8. IMP-06 — Regressão integrada e revisão final

- [ ] 8.1 Executar restore locked, build Release, testes de toda solução backend, format sem escrita e auditoria transitiva; registrar resultados reais e bloqueios, incluindo publicação/execução do console com ambiente previsto, sem teste em base real (CA-087).
- [ ] 8.2 Executar testes/build frontend padrão e local, E2E demo/local/fixture e testes de proxy Node/CLI conforme scripts existentes; registrar resultados e verificações não executadas sem confundir smoke/compilação com homologação (CA-087).
- [ ] 8.3 Revisar matriz CA-079–087 contra todas as nove deltas e evidências; conferir diff, logs/artefatos e ignore/arquivos rastreados para zero dados pessoais, original, backups/bancos ou credenciais versionados; validar `openspec validate importacao-planilha --strict` e `git diff --check`, documentando limitações sem executar carga real.

## Workflow follow-up

- Depois de concluir todo o escopo autorizado e verificações acima, sincronizar specs e
  arquivar automaticamente pelo fluxo OpenSpec; conferir o resultado e incluí-lo no PR.
- Abrir um único PR da feature para main usando `.github/pull_request_template.md`,
  referenciando PRD/TDD/Change arquivada e verificações reais; sem PR antecipado.
- Merge exige autorização explícita e revisões/proteções do repositório; não usar push direto.
- Preparar/conferir cópia preenchida e executar carga real somente com autorização
  posterior própria, identificando responsável, fonte, destino e salvaguardas.
- Distribuição Tauri e corte operacional pertencem a etapas futuras, fora desta Change.
