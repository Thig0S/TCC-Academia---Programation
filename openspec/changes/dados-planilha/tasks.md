# Tasks

Apply autorizado pelo usuário para continuar esta Change até sua conclusão. O trabalho
ocorre na feature branch `feature/dados-planilha`, usa exclusivamente fixtures
sintéticas e registra verificações reais por tarefa. Referências: PRD/FON-051/RF-051–055/
RN-032–033/CA-088–094, TDD/DEC-046, `proposal.md`, `design.md` e três deltas em `specs/`.

Todos os testes/ensaios abaixo usam somente fixtures sintéticas e diretórios próprios.
Cada funcionalidade deve incluir seus testes/documentação e commit coerente na mesma
feature branch. Não executar conversão/carga da planilha real para marcar tarefas.

Critério transversal: demonstração ponta a ponta com SQLite isolado persistente,
regras/consultas/escritas no backend e frontend pela API. Não codificar a carteira
real na interface. Simulações confirmadas persistem após reload/reinício; apenas
escolha explícita de outra base permite recomeçar, sem reset automático da anterior.

## 1. DAD-01 — Contratos de preparação e formato v2

- [x] 1.1 Introduzir contratos tipados de trabalho/manifesto e v2 conforme Design, mantendo v1; documentar esquema exato e gramática em documentos novos de formato/conversão, com exemplos sintéticos. Verificar cabeçalhos, tipos, versões, unicidades, sete resumos e contagem por linha física, incluindo aba sem selecionados e zero entidades globais recusado como avaliação sem carteira (CA-090/091).
- [x] 1.2 Criar fixtures sintéticas independentes representando quatro abas, linha com várias entidades, homônimos/PC reiniciada, pendências e fonte com auxiliares/mesclagens; fixar oráculos literais de seleção/totais e digests v1. Verificar que nenhuma fixture abre fonte real e documentar a matriz de casos/privacidade (CA-088–093).

## 2. DAD-02 — Fonte segura e candidatos revisáveis

- [x] 2.1 Implementar leitor original read-only separado do leitor padronizado, com inventário de linhas/colunas auxiliares/mesclagens e limites ZIP/XML; testar quatro abas, cabeçalho repetido, linha só formatada, aba inesperada/ausente, fórmulas/macros/links/DTD/criptografia, limites e cancelamento. Confirmar hash-fonte inalterado, ausência de SQLite e diagnósticos sem canários privados; documentar formatos recusados (CA-088/089).
- [x] 2.2 Implementar leitura tipada conservadora de datas 1900/1904/texto e valores decimais/contatos, sugestões de agrupamento e evidência visual; testar serial 60, frações/horas, datas inválidas, centavos não exatos, texto misto, zeros iniciais, estilos ambíguos, nomes repetidos e extração apenas com rótulos explícitos `CPF:`/`TEL:`. Verificar que cor não cria montante e que agrupamento/contato sugeridos exigem conferência; registrar regras no guia (CA-089).
- [x] 2.3 Ligar `preparar-original` à CLI e gerar pacote novo com fonte copiada/hash, trabalho revisável e manifesto inicial; testar processo real com XLSX sintético, caminhos inválidos, colisão, limpeza de temporários próprios e código 0 sem aprovação/carga. Exercitar comando documentado e conferir bytes/versão-fonte e campos de revisão (CA-088/094).

## 3. DAD-03 — Revisão, seleção e exportação

- [x] 3.1 Implementar leitura/validação das decisões de trabalho, exclusão por contrato inteiro e cobertura integral das quatro abas. Testar fronteira ambígua, exclusão de grupo, referência cruzada, pendência em incluído, linha omitida, falsa classificação não financeira e duplicata; impedir exportação inconsistente. Documentar responsabilidade do solicitante e aprovação da equipe separada (CA-089/090).
- [x] 3.2 Implementar manifesto fechado canônico e exportação `exportar-selecao` para v2 sem acesso a banco. Testar contagens por coordenada, seleção parcial, sete totais/saldo conforme domínio, valores desconhecidos excluídos sem zero presumido, fonte alterada, hash/digest alterado por edição e estabilidade por reempacotamento; documentar identidade vinculada e nenhum aceite automático (CA-090/091/094). Verificação: 11 testes focados aprovados (exportador, processo CLI, preparação e validação do trabalho), `openspec validate dados-planilha --strict` e `git diff --check`; sem acesso a SQLite.

## 4. DAD-04 — Importação v2 e persistência

- [x] 4.1 Implementar modelo/leitor/validador/canonicalizador v2 e dispatch versionado de modelo/validar/prévia, sem relaxar v1. Testar mesma linha com venda/parcela/recebimento, vínculos tipados/canônicos/duplicatas, origens inventadas contra manifesto, ausência/zero em aba selecionada e versão desconhecida/mista; comparar digests v1 de referência. Documentar modelo v2 e mensagens seguras (CA-091). Verificação: 17 testes focados de leitura/prévia/canonicalização v1, exportação/leitura/manifesto v2 e CLI aprovados; build Release do Importador sem avisos; `openspec validate dados-planilha --strict` e `git diff --check` aprovados. Aplicação v2 continua intencionalmente indisponível nesta tarefa.
- [x] 4.2 Adicionar migration nova, tabelas de origens/vínculos v2 e metadados versionados do lote; atualizar snapshot/inspetor/reidratação e consulta. Testar SQLite real v1 antes/depois com IDs/digest/revisão intactos, constraints/FKs, nulabilidade/proveniência inválida e schema futuro/alheio recusados. Documentar backup pré-startup e rollback sem downgrade (CA-091). Verificação: 35 testes SQLite focados (schema/migration, inicializador, backup, restauração e consulta) aprovados; `dotnet ef migrations has-pending-model-changes` sem drift, validação OpenSpec estrita e `git diff --check` aprovados. Down da nova migration recusa downgrade preservando os dados.
- [x] 4.3 Estender aplicação/CLI para validar manifesto vinculado e confirmar v2 integralmente na transação existente. Testar lease/backup/revisão, manifesto ausente/divergente, banco populado, falha intermediária/cancelamento, concorrência, replay v1/v2 e resposta perdida depois do commit; consultar lote sem repetir a escrita. Documentar `--manifesto`, códigos e limite de autorização humana (CA-090/091). Verificação: 34 testes focados de aplicação v2, aplicador v1, CLI, schema e consulta aprovados; cenário SQLite sintético confirmou rollback por falha/cancelamento, lease e revisão divergente sem escrita, resposta perdida após commit recuperada por replay, manifesto divergente/ausente recusado e leitura do lote/totais sem nova escrita. Build Release sem avisos; `openspec validate dados-planilha --strict` e `git diff --check` aprovados. As rotas v1 permanecem cobertas sem alteração semântica.
- [x] 4.4 Atualizar backup/restauração e preservação de vínculos nas escritas comerciais. Testar reabertura, IDs/digests/origens/metadados novos após editar/pagar/corrigir/status, backup consistente, restauração e salvaguarda, sem perda das tabelas novas e sem mudar lotes v1; exercitar comandos do guia em base sintética (CA-091/093). Verificação: 40 testes focados de backup, restauração, aplicação/exportação v2 e gravação comercial aprovados; fixtures SQLite sintéticas confirmaram lotes v1 e v2 lado a lado, hash/digest/finalidade/escopo, origem/vínculos e sete totais (incluindo zero conferido), reabertura, restauração e salvaguarda. Após a aplicação v2, teste editou venda importada, alterou e restaurou status e executou pagamento/correção em venda nativa no mesmo banco; revisão comercial avançou sem alterar os metadados/proveniência v2, que foram relidos por consulta SQL. Testes comerciais v1 também preservam seus metadados. Os testes de processo CLI exercitam backup/restauração sintéticos. `dotnet test --project tests/VendasEmAberto.IntegrationTests/VendasEmAberto.IntegrationTests.csproj -c Release --no-restore --filter ...` aprovado; sem fonte real.

## 5. DAD-05 — Sessão local de avaliação

- [x] 5.1 Adicionar flag explícita `-Evaluation` ao launcher com `-DatabasePath` obrigatório, contexto backend e conferência de finalidade/lote antes de habilitar avaliação. Testar preflight sem argumento, caminho inválido/metadados ausentes, ambiente restaurado, segredo efêmero comum e cleanup; verificar banco padrão/sentinela intocado e documentar comando proposto (CA-092). Verificação: 10 testes `ConfiguracaoHostApiTests` aprovados, incluindo recusa de lote ausente, aceitação do lote v2 sintético completo e preservação do caminho/arquivo padrão quando falta destino explícito; `Run-LocalApi.Tests.ps1` aprovou 70 verificações, incluindo caminho relativo/pai ausente, flag sem argumento mesmo com variável herdada, restauração do modo anterior, segredo efêmero e encerramento das árvores. Build Release da API sem avisos; `git diff --check` e OpenSpec estrito aprovados. O runbook documenta o comando e alerta que UI/endpoint permanecem pendentes até DAD-05.2/05.3. Nenhuma base real foi aberta.
- [x] 5.2 Adicionar endpoint autenticado de sessão e mapper Angular estrito para modo/escopo/lote sanitizados. Testar HTTP com SQLite sintético, 401, no-store, contexto incompatível, ausência de caminho/manifesto/segredo na resposta e erro bloqueando comandos em vez de fallback; preservar contratos financeiros/demo e documentar endpoint (CA-092/094). Verificação: 12 testes focados de endpoint/configuração aprovados; HTTP com lote v2 sintético retornou somente modo, LoteId opaco e escopo, modo local omitiu metadados de seleção, chamadas anônimas retornaram 401 e as respostas foram `no-store`. Mapper Angular rejeita modo/escopo inválidos, campos incompletos e propriedades extras, incluindo campos privados; falha/contrato inválido permanece erro, sem fallback. Suíte frontend completa: 574 testes aprovados; build Release da API aprovado nos testes. Endpoint documentado. A UI ainda não usa o contexto até DAD-05.3; nenhum fallback de fonte foi adicionado.
- [ ] 5.3 Exibir aviso persistente de avaliação/simulações e seleção parcial, identidade sanitizada em Configurações e avisos nas confirmações. Testar componentes nos dois temas, teclado/foco/anúncios, loading/erro e distinção do modo local comum/demo; verificar referência do dia de abertura sem deslocar vencimentos e documentar comportamento (CA-092/093).

## 6. DAD-06 — Ensaio integrado e entrega técnica

- [ ] 6.1 Executar fluxo sintético ponta a ponta fonte → candidatos → revisão → seleção parcial → v2 → SQLite → API → browser, com backend e SQLite reais de teste, sem mocks de sucesso financeiro. Confirmar edição/baixa/correção, conferir pelo backend IDs, valores e revisão persistidos após reload/reinício e injetar perda de resposta sem falsificar commit. Testar API indisponível sem fallback para seed ou sucesso somente no browser; conferir origens, totais, aviso e recuperação em viewports desktop/mobile. Gerar outra seleção em outro banco vazio e provar que fonte/base anterior/sentinela operacional ficam intactas; registrar evidências sintéticas e limites de zoom/leitor de tela (CA-092/093).
- [ ] 6.2 Entregar runbook privado de autorização, preparação, conferência da equipe por fonte/manifesto/lote/totais, backup, aplicação offline, consulta, abertura da avaliação e roteiro de tarefas. Exercitar comandos com temporários sintéticos, distinguir gate de dados de avaliação humana, orientar capturas/traces desativados e retenção decidida pelo responsável. Nenhuma execução real faz parte desta tarefa (CA-094).
- [ ] 6.3 Executar em `backend/` restore locked, build Release, testes completos e format sem escrita; em `frontend/` testes/build padrão e local, proxy, harness PowerShell e E2E demo/local. Validar Change OpenSpec estrita, diff e arquivos rastreados/ignorados; registrar resultados reais e verificações não executadas. Auditar fontes, assets e bundle para ausência de carteira real/seed derivado da planilha; usar canários exclusivamente sintéticos, sem copiar dados reais para testes/build. Confirmar ausência de planilha preenchida, manifesto, banco, backup, nomes/contatos ou captura real no Git (CA-093/094).

## Workflow follow-up

- A implementação técnica está autorizada; essa autorização não inclui preparar ou
  aplicar a fonte real, abrir PR antes do término, ou mesclar.
- Após todo apply técnico autorizado e verificações concluídas: sincronizar specs,
  arquivar Change e conferir archive; abrir um único PR para `main` com template padrão,
  referências e limites. Não arquivar nem abrir PR antecipadamente por planejamento.
- Não mesclar sem autorização explícita. Não misturar alterações alheias nos commits.
- Gate privado posterior exige nova solicitação: diretório fora do repo, versão da
  fonte/referência, representante da equipe, preparação/revisão, aprovação vinculada
  aos digests e autorização explícita do destino antes da carga. Isso não é pendência
  oculta do apply técnico nem autorização de corte operacional.
