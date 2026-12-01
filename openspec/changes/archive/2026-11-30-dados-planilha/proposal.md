# Proposal

## Why

A equipe precisa validar a aplicação reconhecendo os contratos da planilha, mas a
ferramenta existente só importa XLSX padronizado preparado manualmente. Uma conversão
assistida e rastreável permitirá avaliação privada sem inventar histórico, alterar a
operação ou expor a carteira em demonstração pública.

A demonstração será ponta a ponta: SQLite isolado como fonte persistente, backend
responsável pelas regras/consultas/escritas e frontend como interface pela API local.
Não será uma reprodução da carteira codificada no frontend ou uma simulação apenas
em memória no browser.

## What Changes

- Adicionar conversor local somente leitura das quatro abas para pacote privado de
  trabalho, propostas e pendências revisáveis em planilha/CLI.
- Selecionar contratos completos conferidos pelo solicitante e aprovados pela equipe;
  excluir contratos pendentes com manifesto explícito de cobertura e motivos.
- Evoluir para formato v2 com múltiplas entidades vinculadas à mesma linha real e
  preservar leitura, digest/replay e dados v1; adicionar migration compatível.
- Oferecer sessão local de avaliação com banco explícito isolado, aviso de escopo
  parcial e simulações descartáveis; complementações usam outro banco vazio.
- Persistir edições e pagamentos simulados pelo backend nesse SQLite, conservando-os
  após reload/reinício; recomeçar exige escolha explícita de outra base. API
  indisponível não ativa dados fixos nem confirmação fictícia no browser.
- Entregar testes sintéticos e runbook com gate separado de preparação/carga privada.

Fora: carga real durante desenvolvimento, carteira real em código/assets/bundle
Angular, upload web, interpretação financeira sem conferência, mesclagem incremental,
Tauri, publicação de dados reais e corte operacional. Dados reais só serão carregados
posteriormente, após revisão do solicitante, aprovação da equipe e autorização própria.

## Capabilities

### New Capabilities

- `preparacao-validacao-planilha`: conversão assistida, revisão, cobertura da seleção
  e autorização separada para avaliação privada.

### Modified Capabilities

- `importacao-vendas`: formato versionado v2 e origens compartilhadas, mantendo v1 e
  importação integral somente do subconjunto aprovado.
- `integracao-local-vendas`: sessão de avaliação identificada, com destino explícito
  e simulações isoladas da operação e da demonstração pública.

## Impact

PRD/FON-051/RF-051–055/CA-088–094 e TDD/DEC-046. Afeta console
`VendasEmAberto.Importador`, componentes de importação na Infraestrutura, metadados
e migration SQLite, API de identificação da sessão, launcher PowerShell, mappers e
avisos Angular, testes e runbooks. Reutiliza OpenXML e contratos financeiros atuais;
sem nova dependência obrigatória, sem mudança na autenticação e sem leitura de células
reais nesta proposta. Não há código implementado por estes artefatos.
