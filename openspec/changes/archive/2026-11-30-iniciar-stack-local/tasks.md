# Tasks

## 1. Launcher integrado e ciclo de processos

- [x] 1.1 Adicionar opção explícita `-StartFrontend` a `backend/Run-LocalApi.ps1`; gerar segredo novo de 32 bytes para cada stack, compartilhá-lo apenas pelo ambiente de `dotnet run` e `npm run start:local`, preservar o modo API-only e testar segredo canônico/igual, ausência em argumentos/saída, restauração do ambiente e preflight de dependências com `powershell -NoProfile -File tests/Run-LocalApi.Tests.ps1` em `backend/`. Resultado: 49 verificações do harness passaram em Windows PowerShell; os modos API-only e stack são exercitados com processos mockados, incluindo Base64 canônico, igualdade da credencial, ausência em args/saída e restauração do ambiente.
- [x] 1.2 Monitorar API e frontend no modo stack e finalizar ambas as árvores em encerramento, Ctrl+C ou falha de startup; testar cada caminho de saída/limpeza no harness PowerShell e verificar que não ficam processos/portas próprios órfãos. Resultado: o harness passou 62 verificações, incluindo saída de cada processo, falha ao iniciar API e interrupção simulada, confirmando restauração do ambiente e encerramento dos processos restantes. Smoke real foi encerrado e as portas alternativas 4317/54317 foram confirmadas livres.

## 2. Documentação e integração

- [x] 2.1 Documentar em `backend/README.md` o comando `Run-LocalApi.ps1 -StartFrontend`, modo de uso, destinos/portas padrão, pré-requisitos npm e que segredo é efêmero, comum aos processos e não persistido; conferir cada comando/documento sem expor valores.
- [x] 2.2 Executar smoke sintético da stack com banco temporário, confirmar `/health`, UI local e consulta autenticada passando pelo proxy, depois interromper e confirmar limpeza; executar regressões pertinentes de API, proxy e Playwright local, registrar resultados reais e atualizar documentação/tarefa. Resultado: smoke em portas 4317/54317, `/health` 200 `Healthy`, UI 200, consulta same-origin pelo proxy 200 com coleção vazia, listeners liberados; `powershell -NoProfile -File tests/Run-LocalApi.Tests.ps1` 62 verificações; `PLAYWRIGHT_PROXY_TEST_UI_PORT=4317 npm run test:proxy-local:cli` 2/2; `PLAYWRIGHT_LOCAL_UI_PORT=4317 npm run test:e2e:local` 30/30 nos dois viewports; `npm run format:check` aprovado; `openspec validate iniciar-stack-local --strict` válido. Porta padrão 4200 do PID alheio 15644 permaneceu intocada.

## Workflow follow-up

- Após concluir verificações, sincronizar `api-local-vendas` e arquivar a Change.
- Incluir commits desta Change no PR #43 já aberto; não criar PR separado nem mesclar sem autorização explícita.
