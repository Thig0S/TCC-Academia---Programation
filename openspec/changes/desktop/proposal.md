# Proposal

## Why

A stack Angular → API .NET → SQLite já existe, mas a execução integrada depende do
proxy do Angular CLI e de ferramentas de desenvolvimento. Um piloto Tauri permite
validar instalação e persistência em máquina Windows limpa antes de considerar
qualquer liberação operacional para a ótica.

## What Changes

- Criar piloto Windows x64 com Tauri 2, Angular empacotado e executáveis .NET
  autocontidos, sem Node/SDK/runtime .NET previamente instalado no destino.
- Usar o asset de marca fornecido como ícone do aplicativo desktop e favicon local,
  preservando a independência das composições web.
- Introduzir ponte nativa restrita, preservando contratos e confirmação incerta;
  credencial efêmera permanece fora do JavaScript e CORS continua desligado.
- Supervisionar backend com handshake, instância única, encerramento gracioso e
  proteção contra processos órfãos; não adotar API já existente na porta.
- Usar banco próprio do piloto, vazio inicialmente, aviso de dados fictícios e
  persistência após reload/reinício, com backup verificado antes de reabrir base.
- Gerar instalador privado por usuário, WebView2 offline, versão/checksum e
  procedimento de recuperação, preservando dados na reinstalação/desinstalação.
- Manter demonstração web e stack local de desenvolvimento independentes.
- Adicionar atalho lateral “Cadastrar Venda” para a rota de cadastro já existente.
- Fora: operação/dados reais, importação pelo piloto, cloud, contas, updater,
  certificado comercial, outras plataformas e novas regras financeiras.

Escopo original confirmado no Harness como planejamento; posteriormente, o usuário
autorizou apply para a Change `desktop`. O progresso comprovado está em `tasks.md`;
instalação/runtime completo ainda pendente mantém a Change aberta, sem archive ou PR
de entrega antecipado.

## Capabilities

### New Capabilities

- `execucao-desktop`: ciclo de vida nativo, identidade/prontidão do backend,
  isolamento do banco do piloto, instância única e encerramento recuperável.
- `distribuicao-desktop`: pacote Windows autocontido/offline, instalação por usuário,
  preservação de dados, recuperação e evidências de release privado.

### Modified Capabilities

- `integracao-local-vendas`: distinguir composição desktop da web local e permitir
  ponte nativa restrita no desktop, mantendo o proxy/gate do desenvolvimento web.
- `api-local-vendas`: adicionar supervisão opt-in por canal privado do processo pai,
  sem mudar endpoints comerciais, autenticação ou execução API-only.

`recuperacao-banco-local` é reutilizada sem alterar seus requisitos: o piloto apenas
orquestra backup/recuperação existentes, não cria um segundo mecanismo SQLite.

## Impact

Planejamento original: `docs/prd/vendas-em-aberto.md` (FON-052/053, RF-DESK-056–062,
RNF-013–015, CA-095–102) → `docs/tdd/tdd.md` (DEC-051, DESK-01–05). Addendum
FON-059/RF-061/CA-111 e DEC-057 amplia a navegação desta Change. O pedido de mover o
gráfico dos recebimentos foi revogado em FON-060; sua posição original em RF-060 é
mantida.
Implementação futura: `desktop/`, configuração/composição/transporte Angular,
controle de ciclo de vida opt-in na API, scripts de publicação e runbook/evidências.
Novas dependências Tauri/Rust/Windows serão fixadas e verificadas no apply;
baselines Angular/.NET e schema comercial não mudam. Instalador inicial não assinado,
somente privado; avisos do Windows e compatibilidade comprovada serão documentados.
