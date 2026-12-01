# Roteiro de teste do instalador — Windows x64

Use somente em uma máquina de teste Windows x64. Não use dados comerciais reais.
Não desative SmartScreen, antivírus ou outras proteções. O piloto não é assinado e
o Windows pode exibir um aviso; se a política da máquina impedir a execução, pare e
registre a mensagem em vez de contorná-la.

## Candidato

- Arquivo: `Vendas em Aberto Piloto Desktop_0.1.0_x64-setup.exe`
- Origem no checkout que gerou o pacote:
  `desktop/target/release/bundle/nsis/`
- Tamanho esperado: 345.125.268 bytes (329,14 MiB).
- SHA-256 esperado:
  `2FFD92D4AE67DB47B5C893A4486193C656A1D42B0C1F4B00B158CADCF99F23C1`
- Produto/versão: Vendas em Aberto Piloto Desktop 0.1.0, Windows x64.
- Este candidato foi compilado com NSIS por usuário e WebView2 `offlineInstaller`.
  A configuração/build não comprovam que a instalação funciona.

Copie o arquivo completo para a máquina de teste por um meio disponível. Para
verificar a cópia em PowerShell:

```powershell
Get-FileHash ".\Vendas em Aberto Piloto Desktop_0.1.0_x64-setup.exe" -Algorithm SHA256
```

Se o arquivo tiver sido renomeado ao copiar, atualize o caminho no comando; compare
o resultado ao SHA-256 acima. Se não coincidir, não execute o pacote.

## Preparação e execução

Antes de iniciar os testes, execute o inventário somente de leitura incluído no
repositório, em PowerShell:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\VERIFICAR-AMBIENTE-TESTE.ps1
```

Se o instalador estiver na máquina, passe seu caminho entre aspas para verificar o
checksum sem executar o setup:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\VERIFICAR-AMBIENTE-TESTE.ps1 `
  -SetupPath '.\Vendas em Aberto Piloto Desktop_0.1.0_x64-setup.exe'
```

O script não instala, remove ou altera componentes. Ele informa versões/indicadores,
sem imprimir caminhos pessoais. Retorne a saída para registrar o ambiente; não envie
nomes de usuário, dados pessoais ou o instalador.

1. Antes de instalar, anote edição/versão/build e arquitetura do Windows, se há
   conexão de rede, e se o Microsoft Edge WebView2 Runtime está presente (inclua a
   versão, se houver). Anote também se Node, SDK/runtime .NET ou outras ferramentas
   de desenvolvimento estão instalados; não instale dependências para fazer o teste.
2. Para o cenário offline, desconecte a rede antes de iniciar o setup e mantenha-a
   desconectada até terminar a verificação. Se possível, use uma máquina/VM sem
   ferramentas de desenvolvimento e sem WebView2 Runtime.
3. Execute o setup sem elevar manualmente privilégios. Registre qualquer prompt de
   permissão, aviso de segurança ou erro exatamente como apresentado; não contorne
   controles do Windows. Registre se o WebView2 foi instalado pelo pacote e se houve
   solicitação de privilégios ou conectividade.
4. Conclua a instalação por usuário, confira a criação do atalho e abra o aplicativo.
   Aguarde o estado de inicialização e confirme que aparece o aviso permanente de
   piloto/dados fictícios. Se houver falha, não tente iniciar uma API separada nem
   altere arquivos/configurações do pacote.
5. Confirme o estado vazio. Cadastre uma única venda com dados claramente sintéticos
   (por exemplo, cliente `TESTE PILOTO`, telefone fictício e valores de teste), feche
   normalmente o aplicativo, abra-o pelo atalho e confirme que a mesma venda continua
   presente. Não repita o cadastro se houver resultado incerto: primeiro consulte a
   venda persistida.
6. Anote duração aproximada, resultado, mensagens e limitações. Não desinstale ainda;
   preservaremos a instalação para o ciclo separado de manutenção/desinstalação da
   tarefa 6.2.

## Evidência a retornar

Envie apenas resultados e dados ambientais não pessoais:

- SHA-256 verificado (sim/não; não envie o instalador de volta se divergente).
- Edição/build/arquitetura do Windows.
- Estado da rede e presença/versão do WebView2 antes e depois.
- Presença/ausência das ferramentas de desenvolvimento mencionadas acima.
- Prompts de permissão/segurança, resultado da instalação, atalho e abertura.
- Resultado de abertura, cadastro sintético, fechamento, reabertura e persistência.
- Erros ou limitações observados.

O relato do teste será registrado como evidência informada pelo usuário, não como
verificação independente do agente. Não publique dados pessoais. A aceitação continua
pendente até revisão dos resultados e, se necessário, reprodução/inspeção do pacote.
