# Design

## Context

Consulte `proposal.md` para o problema. `Program.cs` já chama
`ConfigureKestrel(...Listen(IPAddress.Loopback, porta))`; a guarda em
`ConfiguracaoBackend` interrompe a inicialização se encontrar qualquer configuração
cross-server de URL/porta, mesmo que esse endpoint explícito tenha precedência no
Kestrel. A capability `api-local-vendas` exige loopback e permite configurar a porta
somente por `Backend__Porta`.

## Goals / Non-Goals

**Goals:**

- Deixar o bind explícito em loopback como autoridade mesmo quando o processo herdar URLs genéricas.
- Manter bloqueio explícito para endpoints Kestrel nomeados que poderiam adicionar listeners.
- Dar cobertura por teste unitário e processo Kestrel real.

**Non-Goals:**

- Aceitar configuração de LAN, HTTPS, portas dinâmicas ou `Kestrel:Endpoints`.
- Alterar persistência, segredo, contrato HTTP, schema, dependências ou configuração do frontend.
- Limpar ou reescrever variáveis do ambiente do processo.

## Decisions

1. **Ignorar configurações cross-server genéricas.** `--urls`, chaves `urls`, `http_ports` e `https_ports`, e variáveis `ASPNETCORE_*`/`DOTNET_*` correspondentes não serão motivo de falha na guarda. O Kestrel documenta que endpoints registrados via `Listen` prevalecem sobre `UseUrls` e URLs genéricas; o código continua registrando somente `IPAddress.Loopback` e a porta validada em `Backend__Porta`. Alternativa rejeitada: remover essas variáveis do ambiente em runtime, pois altera estado global do processo e oculta a origem da configuração.

2. **Continuar rejeitando configuração Kestrel específica.** Argumentos, configuração e variáveis `Kestrel__Endpoints__*` continuam bloqueados antes de I/O. São endpoints nomeados do próprio Kestrel, não meros hints de URL; não serão silenciosamente aceitos, mesmo com o endpoint de código configurado. O erro será específico a `Kestrel:Endpoints` e não ecoará valores.

3. **Verificar precedência no host real.** Testes unitários cobrem a classificação das fontes. Smoke da DLL Release define uma URL genérica para `0.0.0.0` em porta distinta e `Backend__Porta` local, verifica `/health`, consulta o endereço local de listen e confirma ausência de listeners nas demais interfaces/portas.

## Risks / Trade-offs

- [Uma mudança futura pode remover ou alterar o bind `Listen` explícito] → teste de smoke deve provar endereço e porta reais, além dos unitários.
- [Configuração Kestrel nomeada continua causando falha em alguns ambientes] → manter erro de diagnóstico claro; essa falha é intencional para preservar a fronteira, e não será contornada silenciosamente.
- [Framework pode emitir aviso sobre URLs genéricas ignoradas] → verificar logs do smoke; a prioridade é não falhar nem ampliar o bind.

## Migration Plan

Não há migração de dados ou deployment. Atualizar validador/testes/documentação e provar startup real; a execução continua usando `Backend__Porta`, `Backend__CaminhoBanco` e `Backend__SegredoLocal`. Reversão: reverter o commit desta correção, sem tocar no banco. A alteração será enviada como atualização do PR #42 existente.
