# Design

## Context

Motivação e escopo em `proposal.md`. Fonte técnica central:
`docs/tdd/tdd.md`, DEC-051; produto em `docs/prd/vendas-em-aberto.md`, RF-DESK-056–062 e
CA-095–102. Esta Change atravessa frontend, processos, segurança e distribuição;
portanto o desenho é necessário, não um artefato opcional dispensado.

Estado observado: `FonteVendasHttp` e `SessaoHttp` usam `HttpClient` com rotas
relativas; `angular.json` mantém demo padrão e proxy só no modo local. API exige
Bearer e prepara/migra SQLite antes de servir. CLI Importador já implementa backup
verificado/restauração offline. Nenhuma dessas evidências comprova Tauri instalado,
build nativo ou instalador testado. DEC-051 registra as fontes locais e documentação
Tauri v2/Angular/.NET consultada nesta proposta.

## Goals / Non-Goals

**Goals:**
- Reutilizar contratos financeiros e tratamento de incerteza por substituição do
  transporte, não por duplicação de domínio.
- Controlar explicitamente a identidade e o ciclo de vida dos processos próprios.
- Entregar stack offline verificável e recuperação executável sem SDK no destino.

**Non-Goals:**
- Transformar IPC em cliente HTTP/shell/filesystem genérico.
- Usar o piloto para acessar a base padrão, dados importados ou operação real.
- Atualizar Angular/.NET, criar schema financeiro ou prometer defesa contra malware
  executando sob a mesma conta Windows.

## Decisions

### 1. Composição desktop e transporte substituível

Implementar build `desktop` otimizado separado com provedores próprios e saída
distinta; manter demo/local intocados. Registrar `HttpBackend` desktop que reconhece
rotas comerciais relativas e as converte para enum de operação IPC, com parâmetros
e body estruturados. Reutilizar `FonteVendasHttp`, `SessaoHttp`, validadores de
contrato, controle de confirmações e modelos existentes.

O backend do HttpClient produz `HttpResponse`/`HttpErrorResponse`, preservando código
HTTP, Problem Details, revisão e distinção entre falha e ausência. IPC devolve corpo
JSON textual e status, evitando reinterpretação financeira intermediária. Não
transportar Bearer nem aceitar headers configuráveis. Unsubscribe não implica
cancelamento com rollback; confirmação global deve continuar acompanhada durante
navegação. Nenhuma camada repete escrita automaticamente.

Alternativas rejeitadas: manter Angular CLI no destino viola independência;
adaptador que reimplementa toda a fonte aumenta divergência; chamada direta do
browser exigiria expor credencial ou alterar a fronteira de segurança.

### 2. Ponte nativa de autoridade mínima

```text
Angular desktop --> HttpBackend desktop --> IPC tipado
                                               |
                                  Rust: allowlist + estado pronto
                                               |
                                     HTTP loopback autenticado
                                               |
                                      API .NET --> SQLite
```

Rust constrói método e rota de enum fechado para os GETs de sessão/vendas/detalhe/
resumo/período/relatório/visão geral e cinco comandos atuais. Validar seletores,
codificar IDs/query uma vez e preservar body/contrato. Não aceitar URL/porta/caminho/
comando/header do JS. Cliente HTTP sem proxy de sistema, redirect ou retry; falha
após envio chega ao protocolo de incerteza existente. Não há novo endpoint comercial.

Permissões próprias explicitamente restritas via AppManifest/capabilities, somente
janela/webview principal local; comandos registrados não são privados por padrão.
Sem remote capabilities ou plugins genéricos de shell/HTTP/arquivos no JS. CSP
restringe assets e conexão ao IPC necessário; bloquear navegação remota e fetch
direto da webview ao backend. Testar CSP com estilos Angular reais em vez de desligá-la.

Alternativa de proxy HTTP genérico rejeitada por ampliar autoridade. CORS da API
continua desligado e gate do proxy web permanece inalterado. Referência e revisão
permanecem do fluxo existente, sem JavaScript `number` para revisão.

### 3. Supervisor e protocolo desktop opt-in

Diretório proposto: `desktop/src-tauri/`. Lançar EXEs empacotados por caminho absoluto,
sem shell/PATH. Segredo novo de 32 bytes Base64 apenas no nativo e ambiente do
backend. Sobrescrever destino/porta e neutralizar configuração herdada que poderia
selecionar avaliação, outra base ou listener. Usar 127.0.0.1:5070; se ocupado, falhar
sem matar/adotar o ocupante. Instância única por usuário foca janela existente antes
de iniciar backup/API.

Modo desktop novo da API usa stdin/stdout privados: handshake versionado com nonce
de sessão separado do segredo, emitido somente após `ApplicationStarted`. Validar
marcador do filho vivo e depois GET autenticado `/api/v1/sessao`; não enviar Bearer
antes do marcador. `/health` isolado nunca libera UI. Falha/saída do filho invalida
sessão e impede novos encaminhamentos; não fazer restart automático. Modo API-only
não requer canal nem muda por causa do protocolo.

Associar filhos a Windows Job Object kill-on-close com criação suspensa, associação
e retomada; handle não herdável. Falha de associação impede execução útil do filho.
No Windows, combinar `CREATE_SUSPENDED` com `CREATE_NO_WINDOW` para o backend console,
sem alterar pipes ou handshake; nunca criar console separado nem destacar o processo.
Fechamento normal envia shutdown privado, aguarda até 10s e, se necessário, termina
somente a árvore própria. EOF solicita StopApplication no modo desktop. Prontidão
tem prazo proposto de 30s, sem retry comercial. Falhas de spawn, saída abrupta do
pai, corrida de lançamento e processos alheios precisam de testes Windows reais.

Fechar com confirmação pendente exige diálogo acessível de risco; cancelar mantém
acompanhamento. Confirmar saída não promete rollback. Reabertura sempre orienta
conferência de comandos sem resposta, sem alegar memória durável do rascunho.

Alternativas: apenas `Child.kill` em callback não cobre morte abrupta do pai;
`/health` não comprova identidade; depender do launcher PowerShell manteria requisito
de desenvolvimento e não substituiria supervisão do aplicativo.

Enquanto a consulta inicial da Visão Geral está pendente, a tela apresenta skeleton
no mesmo arranjo de quatro indicadores e três resumos, com estado de status acessível,
sem valores/falsos vazios e removido quando a consulta resolve; redução de movimento
segue a regra global do frontend.

Nos Relatórios, manter o gráfico SVG diário de `recebimentosDiarios` dentro do painel
expansível “Recebimentos no mês”, conforme RF-060/CA-099. O pedido posterior para
realocá-lo ao resumo foi revertido (FON-060); não duplicar o gráfico nem alterar a série.

Na barra lateral, acrescentar “Cadastrar Venda” entre Visão Geral e Vendas, usando o
`routerLink` para a rota já existente `/vendas/nova` e um ícone inline de adição. A
implementação reutiliza a navegação comum e não altera o formulário nem os providers
demo/local/desktop.

### 4. Base isolada e recuperação existente

Destino fixo proposto por DEC-051:
`%LOCALAPPDATA%/VendasEmAberto-PilotoDesktop/vendas.sqlite`.
Criar apenas pasta própria, iniciar vazio e nunca selecionar base por URL/picker ou
converter demo em seed. Aviso do piloto persiste visualmente em todas as telas.

Se arquivo existir, executar CLI `backup` empacotada para nome novo em `backups/`
antes do host migrador; sucesso depende de verificação pelo serviço existente.
Falha/schema desconhecido bloqueia abertura sem reparo/reset. Sem cópia de WAL/SHM
caseira, schema novo ou limpeza automática de backups. Restauração offline usa CLI
com confirmação e salvaguarda; runbook explicita aplicativo fechado e conferência
de commit antes de decidir restaurar. Não expor manutenção arbitrária por IPC.

Alternativa de backup só após startup rejeitada: a migration já poderia ter alterado
a base. Retenção automática fica fora para evitar descarte silencioso de salvaguardas;
documentar consumo de disco e manutenção manual conferida.

### 5. Publicação autocontida e instalador

Publicar API e Importador Release para `win-x64`, self-contained explícito, sem
trimming/NativeAOT. Empacotar diretórios completos como recursos Tauri preservando
layout de runtime/DLLs/configuração/SQLite nativo. O supervisor resolve EXEs nesses
recursos. Não copiar apenas executável via `externalBin`: publish .NET contém
dependências acompanhantes. Single-file com extração não traz benefício suficiente
para a primeira entrega e exige outro conjunto de testes de permissões/extração.

NSIS por usuário com WebView2 offlineInstaller, identidade própria do piloto, versão
semântica e checksum. Sem assinatura/updater. Instalação não migra base, exige app
fechado na manutenção e preserva dados/backups ao remover binários. Build Windows
usa ferramentas de desenvolvimento; destino não. Alvo de evidência: Windows 11 x64
suportado, com build exata registrada. Não prometer Windows 10/ARM.

Para atender o requisito de aplicativo fechado sem terminar processos do usuário,
o app mantém um mutex nomeado na sessão Windows desde antes de criar a janela. Hooks
NSIS `PREINSTALL` e `PREUNINSTALL` consultam o mutex e abortam com orientação quando
o app o mantém; erros de consulta falham fechados. Se o mutex não existir, consultam
Restart Manager para detectar o executável em execução de versões antigas. Um callback
GUI do instalador faz essa pré-checagem antes da página de reinstalação (que pode chamar
o desinstalador anterior); `PREINSTALL` e `PREUNINSTALL` repetem a checagem na etapa
final. As consultas não adquirem nem alteram o mutex e nunca encerram processos. O lock
não é mecanismo de segurança contra a mesma conta; a base e backups ficam no diretório
de dados externo à instalação. Rebuild/auditoria NSIS e testes de update/uninstall com
app aberto/fechado e persistência de IDs/revisão continuam obrigatórios.

O asset `logoTCC.png` fornecido é mantido como fonte local em `frontend/public/imgs/`.
Um derivado quadrado RGBA, centralizado e sem recorte serve como favicon PNG em todas
as composições e como entrada do Tauri CLI para o ícone Windows. O script `icons`
regera os artefatos a partir do favicon controlado; somente o bundle Tauri inclui o
ícone do executável, sem importar APIs Tauri nos builds web/local.

Fixar Tauri/API/CLI e single-instance major 2, cliente HTTP Rust e bindings Windows,
toolchain/MSRV e lockfiles no primeiro trabalho autorizado; auditar licenças e
compatibilidade. Baselines Angular/Node/.NET permanecem. A patch de cada componente
novo ainda não foi verificada; incompatibilidade impede build/release sem troca
silenciosa do desenho. Carregar dependência JS Tauri apenas na composição desktop.

### 6. UI e verificação no aplicativo instalado

Reutilizar formulários, temas, contratos de revisão e conferência. Hash location
somente no desktop é a solução proposta para reload de rotas locais; web mantém
rotas atuais. Acrescentar estados de startup/erro/saída sem controles fictícios.
Verificar foco, teclado, anúncios, temas e zoom nativo 200% no WebView2 real.

Unitários Angular/Rust provam mapeamento e recusas, mas a aceitação exige cenário
WebView2 → IPC → API → SQLite reais: cadastro/edição/status, baixa/correção,
relatório, conflito, perda de resposta após commit e reabertura com mesmos IDs.
Automação nativa é preferida quando houver driver compatível; roteiro manual
reproduzível é obrigatório se não houver. Chromium browser não é prova nativa.

## Risks / Trade-offs

- [Pacote maior] → runtime .NET/WebView2 completos são custo aceito para destino offline.
- [Reputação sem assinatura] → release privado com checksum e aviso; não orientar bypass de proteção.
- [Falhas de ciclo de vida] → Job Object, handshake, invalidação de sessão e testes reais de corrida/queda.
- [Migration destrutiva ou disco cheio] → backup verificado pré-startup; falhar fechado e não apagar backups automaticamente.
- [Diferenças de CSP/roteamento/WebView2] → teste do build empacotado com assets locais, reload e zoom, além das regressões web.
- [VM/driver indisponível] → registrar bloqueio; não marcar matriz como concluída nem arquivar a Change.
- [Atacante na mesma conta] → limite explícito; segredo técnico não é autenticação humana ou proteção antimalware.

## Migration Plan

1. Após revisão e novo pedido de apply, executar DESK-01–05 de DEC-051. DESK-02 e
   testes unitários de DESK-03 podem avançar separadamente após contrato IPC fixado;
   pacote e E2E dependem de ambos. Testar cada funcionalidade antes de seu commit.
2. Primeiro uso cria somente base sintética vazia própria; nenhum dado existente é
   importado ou migrado de outra pasta. Reinstalação usa a base preservada.
3. Atualização manual exige aplicativo fechado; startup cria backup verificado antes
   de preparar base existente. Não adicionar migration de domínio nesta Change.
4. Rollback de binários não implica downgrade de schema. Se incompatível, parar e
   usar procedimento offline explícito com backup compatível e salvaguarda; nunca
   restaurar automaticamente após pagamento incerto.
5. Vincular evidências de VM offline e checksum ao candidato. Sem matriz completa,
   deixar tarefas pendentes. Archive e PR único só após conclusão integral da Change;
   merge continua dependendo de autorização explícita.

## Open Questions

- Build exata da VM Windows 11, versões patch compatíveis/MSRV e disponibilidade de
  driver serão registradas nas fases DESK-01/05. São verificações de ferramenta e
  ambiente; não autorizam relaxar plataforma, segurança, specs ou critérios de aceite.
- Não há decisão de produto bloqueante pendente; detalhes técnicos propostos serão
  revisados antes do apply. Mudança material exige atualizar primeiro PRD/TDD e SDD.
