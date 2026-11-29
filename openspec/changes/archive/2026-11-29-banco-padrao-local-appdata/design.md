# Design

## Context

Consulte `proposal.md` para a motivação e `docs/tdd/tdd.md`/DEC-044 para a decisão
técnica. Atualmente `ConfiguracaoBackend.ObterCaminhoBanco` rejeita valor ausente e
relativo e verifica que o diretório pai explícito existe. `Program.cs` resolve o caminho
antes de validar o segredo. O inicializador SQLite já cria o arquivo ausente e aplica o
schema; ele recusa pai inexistente, diretório como destino e banco incompatível.

## Goals / Non-Goals

**Goals:**

- Fazer o startup sem caminho configurado convergir sempre ao mesmo arquivo persistente
  no diretório local do usuário.
- Criar somente a pasta de aplicação do caminho padrão, e somente após validar segredo,
  porta e endpoints.
- Manter inalterados os caminhos explicitamente configurados, o contrato do segredo,
  a fronteira loopback e a inspeção de banco já existente.

**Non-Goals:**

- Escolher um destino padrão para caminhos relativos/não vazios ou criar seus diretórios.
- Inserir seed, apagar/reparar banco, mudar schema, contrato HTTP ou instalar dependências.
- Remover a geração efêmera de segredo do iniciador de desenvolvimento.

## Decisions

1. **Resolver ausência/vazio com `LocalApplicationData`.** A resolução monta
   `Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
   "VendasEmAberto", "vendas.sqlite")`. Caminho não vazio continua passando pela
   validação atual de absolutidade, pai existente e destino que não seja diretório.
   Se a pasta especial não puder fornecer uma base absoluta, falhar com mensagem segura;
   não cair no diretório corrente nem em outra pasta. Alternativa rejeitada: usar pasta
   de trabalho/repositório ou aceitar caminho relativo.

2. **Separar resolução de criação.** A resolução informa se o caminho veio do fallback,
   sem criar diretórios. `Program.cs` valida endpoints, porta e segredo antes de criar
   qualquer pasta/arquivo; depois, somente para o fallback, cria o diretório
   `VendasEmAberto` (sem criação recursiva de outros ancestrais arbitrários). Para caminho
   explícito não cria pai. Então registra o destino já validado e deixa o inicializador
   SQLite existente criar arquivo/schema. Alternativa rejeitada: criar diretório dentro
   de `ObterCaminhoBanco`, pois isso causaria I/O antes de validar segredo e dificultaria
   provar ausência de efeitos para configurações inválidas.

3. **Deixar o inicializador proteger dados existentes.** Não adicionar outra forma de
   criar arquivo vazio nem alterar a preparação: banco inexistente recebe schema/estado
   inicial sem vendas; banco existente segue a inspeção/migração e recusa conteúdo
   incompatível sem sobrescrita. A pasta padrão pode já existir e `CreateDirectory` é
   idempotente. Falhas de criação devem encerrar startup sem expor caminho pessoal em
   mensagem própria.

4. **Launcher delega o fallback ao host.** Se `-DatabasePath` e a variável de ambiente
   estiverem ausentes/vazios, `Run-LocalApi.ps1` não define `Backend__CaminhoBanco`; se
   um valor explícito existir, mantém as validações atuais. A geração efêmera de segredo,
   restauração do ambiente e diretório de execução permanecem. Alternativa rejeitada:
   duplicar o caminho padrão no PowerShell, o que permitiria divergência entre launcher e
   execução direta.

## Risks / Trade-offs

- [Conta sem `LocalApplicationData` válido ou permissão de escrita] → falhar antes de
  servir com diagnóstico genérico; não usar destino alternativo silencioso.
- [Já existir `vendas.sqlite` incompatível no destino escolhido] → preservar o arquivo e
  recusar startup via inspeção SQLite existente.
- [Padrão do usuário difere de instalações antigas com caminho explícito] → valores
  configurados continuam tendo precedência e o README explica o destino usado quando
  não há valor.

## Migration Plan

Sem migração ou alteração de schema. Primeira execução sem caminho cria pasta, arquivo e
schema vazio em LocalApplicationData. Execuções seguintes reutilizam o banco sem seed.
Configuração explícita continua apontando para o destino anterior. Rollback de código
restaura a obrigatoriedade da variável; não apagar automaticamente o banco criado, para
preservar dados do usuário.
