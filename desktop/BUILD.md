# Build Windows x64

Execute na raiz do repositório em Windows com .NET SDK 10, toolchain Rust/MSVC e
Node/npm disponíveis. Os comandos publicam somente a API e o Importador; não alteram
os modos Angular existentes.

```powershell
.\desktop\scripts\publish-backend.ps1
npm --prefix desktop run tauri -- build --no-bundle
npm --prefix desktop run tauri -- bundle --bundles nsis
```

Os diretórios completos de saída ficam em `desktop/publish/api/` e
`desktop/publish/importador/`. A configuração Tauri copia cada diretório sem achatar
sua estrutura para `$RESOURCE/backend/api/` e `$RESOURCE/backend/importador/`.
Os publishes são ignorados pelo Git e podem ser recriados pelo script.
O ícone Windows é gerado pelo Tauri CLI fixado a partir do favicon SVG existente do
frontend (`frontend/public/favicon.svg`), sem introduzir outra fonte visual.

Os lockfiles NuGet dos projetos passaram a registrar também o grafo `net10.0/win-x64`
do SQLite nativo (`SQLitePCLRaw.lib.e_sqlite3` 2.1.14). Nenhuma versão de pacote
existente foi trocada; a entrada de runtime é necessária para restauração bloqueada
do publish autocontido Windows.

O script fixa `Release`, `win-x64`, `--self-contained true`,
`PublishTrimmed=false`, `PublishSingleFile=false` e `PublishAot=false`; não publica
em `bin/obj` nem altera os projetos .NET.

## Verificação registrada

Em 1º de dezembro de 2026, o script publicou API e Importador e os executáveis
foram exercitados diretamente de `desktop/publish/`, fora de `bin/obj`:

- API: iniciou com segredo e banco sintéticos temporários, respondeu `Healthy` em
  `127.0.0.1:54783` e foi encerrada pelo teste.
- Importador: `VendasEmAberto.Importador.exe modelo-v2 <arquivo-temporário>` retornou
  sucesso e criou uma planilha modelo sintética.
- Os dois diretórios contêm EXE, `.deps.json`, `.runtimeconfig.json`, `hostfxr.dll`,
  `hostpolicy.dll`, `coreclr.dll` e `e_sqlite3.dll`. O publish da API também contém
  `appsettings.json` e `appsettings.Development.json`.
- `npm run build` Angular existente passou e gerou `frontend/dist/vendas-em-aberto`,
  usado como `frontendDist` temporário da estrutura Tauri.
- `npm --prefix desktop run tauri -- build --no-bundle` gerou o executável Tauri
  Release Windows x64. O bundle NSIS de verificação gerou
  `desktop/target/release/bundle/nsis/Vendas em Aberto Piloto Desktop_0.1.0_x64-setup.exe`
  (45.055.920 bytes). O script NSIS contém exatamente 361 entradas da publicação
  da API e 223 do Importador, comparadas com a contagem recursiva dos diretórios;
  confirmou os destinos separados `backend/api/` e `backend/importador/` e inclui
  os EXEs, runtime .NET, configurações e DLL nativa SQLite.
- O bundle é apenas candidato técnico: instalação offline, comportamento per-user,
  WebView2 offline e ciclo de instalação/desinstalação serão verificados nas tarefas
  posteriores de distribuição; não foram testados aqui.
