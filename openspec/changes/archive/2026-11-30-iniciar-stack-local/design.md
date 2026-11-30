# Design

## Context

`backend/Run-LocalApi.ps1` já valida destino opcional, cria segredo efêmero quando
necessário e executa `dotnet run`. `frontend/package.json` oferece `start:local`, cujo
proxy valida a credencial no ambiente Node e injeta Bearer somente na chamada local à
API. Sem um iniciador comum, cada processo pode receber credenciais distintas. Ver
`proposal.md`, PRD/RF-038 e TDD/DEC-043/DEC-044.

## Goals / Non-Goals

**Goals:**

- Oferecer modo explícito para iniciar API e frontend local com uma única credencial
  efêmera por sessão e encerrar os processos juntos.
- Preservar completamente o modo API-only existente e as validações de host, banco e
  proxy.

**Non-Goals:**

- Tornar segredo opcional no host, persistir/compartilhar credenciais entre sessões ou
  incluí-las em argumentos, logs, arquivos ou código-fonte.
- Alterar caminho padrão do banco, autenticação, listener, contrato HTTP, Tauri ou
  inicialização de produção.

## Decisions

1. **Estender o iniciador existente com `-StartFrontend`.** Reutilizar
   `backend/Run-LocalApi.ps1` e seu parâmetro `-DatabasePath`; sem a flag conserva o
   caminho API-only. A flag inicia `npm run start:local` a partir de `frontend/` além
   de `dotnet run` a partir de `backend/`. Alternativa de um novo launcher na raiz foi
   rejeitada para não duplicar a validação do caminho e a criação de segredo.

2. **Gerar uma credencial nova no modo stack.** Ao usar `-StartFrontend`, criar 32 bytes
   via `RandomNumberGenerator`, codificá-los em Base64 canônico e substituir qualquer
   valor herdado apenas durante a execução conjunta. `Start-Process` herda o ambiente
   por padrão, então API e proxy recebem o mesmo valor sem transportar segredo em
   argumentos. O modo API-only continua reutilizando segredo já configurado e gerando
   um somente quando ausente.

3. **Monitorar e finalizar as árvores dos dois processos.** Iniciar comandos sem
   segredo em argumentos, monitorar saída de API/frontend e, em saída, erro ou
   interrupção, finalizar descendentes com a árvore de processos do Windows. Restaurar
   variáveis herdadas no `finally` e limpar o buffer de bytes aleatórios. Recusar
   `-StartFrontend` antes de alterar ambiente se não for Windows ou faltarem Node,
   npm/dependências locais.

4. **Manter o perfil local existente como única UI iniciada.** A interface usa
   `npm run start:local` e o proxy/gate já configurados; não inicia demonstração em
   paralelo, não abre listener externo e não seleciona alvo de API do ambiente. Usar
   `VendasLocal__PortaInterface` validada (padrão 4200) tanto no argumento `--port` do
   CLI quanto no gate. A API continua usando `Backend__Porta` e o caminho SQLite atual
   (padrão ou explícito).

## Risks / Trade-offs

- [Uma porta ocupada ou falha de dependência pode encerrar um dos processos] → validar
  pré-condições antes de iniciar, observar ambos e sempre finalizar o outro sem deixar
  árvore órfã.
- [A base LocalApplicationData pode conter dados locais anteriores] → manter a política
  DEC-044, documentar o destino usado e recomendar `-DatabasePath` explícito para
  execução isolada/sintética; não afirmar que a base é demonstração.
- [Logs simultâneos do backend e Angular podem intercalar] → aceitar saída dos processos
  sem transformar segredo em argumento ou diagnóstico; não habilitar dump de ambiente.
- [Interrupção do PowerShell pode dificultar cleanup de descendentes] → cobrir o fluxo
  de interrupção no teste do iniciador e validar ausência de processos/listeners após
  smoke local.

## Migration Plan

Sem migração de dados. Com dependências instaladas, executar em `backend/`:
`./Run-LocalApi.ps1 -StartFrontend`; a API deve servir em loopback e o frontend em
`http://127.0.0.1:<VendasLocal__PortaInterface>` (padrão 4200). Omitir
`-StartFrontend` mantém o uso anterior. Parar o launcher encerra os dois processos e
restaura o ambiente. Nenhum segredo precisa ser copiado ou guardado.
