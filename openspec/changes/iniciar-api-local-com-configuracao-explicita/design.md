# Design

## Context

Consulte `proposal.md` para a motivação e `docs/tdd/tdd.md`/DEC-043 para as decisões
de arquitetura. O host lê `Backend:CaminhoBanco` pela configuração padrão de
`WebApplication.CreateBuilder` (variáveis de ambiente usam `__` para separar níveis),
mas valida caminho absoluto e pai existente antes de construir o host. O segredo é lido
diretamente do ambiente do processo.

## Goals / Non-Goals

**Goals:**

- Tornar o setup local explícito, repetível e menos sujeito a erro de variável ausente.
- Manter a API fail-fast sem fallback, diretório criado pelo host ou mudança no listener.
- Evitar que segredo efêmero seja exposto na linha de comando, log ou arquivo.

**Non-Goals:**

- Criar um destino de banco padrão oculto ou escolher onde o operador armazena dados.
- Configurar conta de usuário, persistir ou exibir segredo, abrir rede ou preparar dados de exemplo.
- Alterar o contrato da API, schema, dependências ou a inicialização de produção/Tauri.

## Decisions

1. **Receber o caminho explicitamente.** `Run-LocalApi.ps1` aceita `-DatabasePath`; se omitido, usa `Backend__CaminhoBanco` já definida no processo. Falta de ambos, caminho relativo, pai ausente ou destino que já é diretório encerra o script antes de chamar `dotnet`. Normaliza o caminho para absoluto sem criar o pai. Exemplo documentado usa `Join-Path $env:LOCALAPPDATA 'VendasEmAberto.sqlite'`, cujo diretório pai já deve existir. Alternativa rejeitada: selecionar um arquivo/pasta padrão ou criar diretórios silenciosamente.

2. **Configurar somente o processo iniciado.** Guardar os valores atuais de `Backend__CaminhoBanco` e `Backend__SegredoLocal`, definir o caminho validado e gerar Base64 canônico de 32 bytes criptograficamente aleatórios apenas se o operador não forneceu segredo. Executar `dotnet run` com working directory `backend/`; restaurar os valores anteriores em `finally`. Não passar segredo em argumentos, não imprimir nem persistir o valor. Usar valor de segredo já configurado sem ecoá-lo.

3. **Manter o host como autoridade.** O script não duplica a preparação SQLite nem altera validações. Teste estático/preflight cobrirá caminho ausente/relativo/pai inexistente; teste do iniciador verificará env recebido, restauração e não vazamento. Smoke real confirmará que o app inicia via script com SQLite temporário e listener loopback.

## Risks / Trade-offs

- [O script depende de PowerShell e `dotnet` disponíveis] → manter `dotnet run` manual documentado para outros iniciadores/plataformas.
- [Uma chamada direta a `dotnet run` continuará falhando se faltar configuração] → documentar o iniciador como comando local recomendado e manter instruções para configurar diretamente.
- [O segredo gerado só é conhecido pelo processo local iniciado] → apropriado para a API local atual; futuras operações/consumidores devem usar um iniciador que forneça também o segredo ao consumidor autorizado, sem publicar o segredo em logs ou URLs.

## Migration Plan

Sem migração de dados ou alteração do host. Usar `Run-LocalApi.ps1 -DatabasePath <caminho absoluto>`; se desejado, banco existente permanece no destino fornecido. Reversão: remover o script e restaurar o comando/documentação anteriores; nenhuma variável permanente é alterada pelo iniciador.
