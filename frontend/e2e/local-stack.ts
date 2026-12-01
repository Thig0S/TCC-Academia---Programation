import { test as base, expect } from '@playwright/test';
import { createHash, randomBytes, randomUUID } from 'node:crypto';
import { spawn, spawnSync, type ChildProcess } from 'node:child_process';
import {
  appendFileSync,
  existsSync,
  mkdtempSync,
  readFileSync,
  rmSync,
  writeFileSync,
} from 'node:fs';
import net from 'node:net';
import os from 'node:os';
import path from 'node:path';

const frontendRoot = path.resolve(process.cwd());
const repositoryRoot = path.resolve(frontendRoot, '..');
const backendRoot = path.join(repositoryRoot, 'backend');
const apiProject = path.join(backendRoot, 'src', 'VendasEmAberto.Api', 'VendasEmAberto.Api.csproj');
const importerProject = path.join(
  backendRoot,
  'src',
  'VendasEmAberto.Importador',
  'VendasEmAberto.Importador.csproj',
);
const integrationTestsProject = path.join(
  backendRoot,
  'tests',
  'VendasEmAberto.IntegrationTests',
  'VendasEmAberto.IntegrationTests.csproj',
);
const uiHost = '127.0.0.1';
const uiPort = Number(process.env['PLAYWRIGHT_LOCAL_UI_PORT'] ?? 4200);
const startupTimeoutMs = 120_000;

interface ChildOutput {
  readonly child: ChildProcess;
  readonly exitou: Promise<{ readonly code: number | null; readonly sinal: NodeJS.Signals | null }>;
}

export interface LocalStack {
  readonly baseURL: string;
  readonly apiURL: string;
  readonly databasePath: string;
  readonly reference: string;
  readonly runId: string;
  readonly logFiles: readonly string[];
  importarLoteSintetico(): Promise<ImportacaoSinteticaE2E>;
  importarSelecaoV2Sintetica(): Promise<SelecaoV2SinteticaE2E>;
  criarOutraSelecaoV2Sintetica(): Promise<void>;
  apiRequest(path: string, init?: RequestInit): Promise<Response>;
  resetDatabase(): Promise<void>;
  restartApi(): Promise<void>;
  stopApi(): Promise<void>;
  logsSemSegredo(): boolean;
  dadosSemSegredo(valor: string): boolean;
  lerLogs(): string;
}

export interface ImportacaoSinteticaE2E {
  readonly loteId: string;
  readonly digest: string;
  readonly referencia: string;
}

export interface SelecaoV2SinteticaE2E {
  readonly loteId: string;
  readonly digest: string;
  readonly digestManifesto: string;
  readonly referencia: string;
  readonly fonteSha256: string;
}

export { expect };

export const test = base.extend<{}, { localStack: LocalStack }>({
  localStack: [
    async ({}, use) => {
      const runDirectory = mkdtempSync(path.join(os.tmpdir(), 'vendas-em-aberto-e2e-'));
      const secret = randomBytes(32).toString('base64');
      const runId = randomUUID();
      const databasePath = path.join(runDirectory, 'local.sqlite');
      const logFiles = [
        path.join(runDirectory, 'api.stdout.log'),
        path.join(runDirectory, 'api.stderr.log'),
        path.join(runDirectory, 'cli.stdout.log'),
        path.join(runDirectory, 'cli.stderr.log'),
      ];
      const leakMarkerPath = path.join(runDirectory, 'credential-check.txt');
      let encontrouSegredoNosLogs = false;
      const caudasDeLog = new Map<string, string>();
      const processos: ChildOutput[] = [];
      let apiPort: number | null = null;
      let apiIniciada = false;
      let apiProcesso: ChildOutput | null = null;
      let apiModoAvaliacao = false;
      let cliIniciado = false;
      let selecaoV2Principal: SelecaoV2SinteticaE2E | null = null;
      const marcadorRedacao = '[credencial removida]'
        .padEnd(secret.length, '*')
        .slice(0, secret.length);

      for (const arquivo of logFiles) writeFileSync(arquivo, '', { flag: 'wx' });
      writeFileSync(leakMarkerPath, 'clean', { flag: 'wx' });

      function registrarSaida(arquivo: string, texto: string): void {
        const combinado = `${caudasDeLog.get(arquivo) ?? ''}${texto}`;
        if (combinado.includes(secret)) {
          encontrouSegredoNosLogs = true;
          writeFileSync(leakMarkerPath, 'credential-detected');
        }
        const redigido = combinado.split(secret).join(marcadorRedacao);
        const limite = Math.max(0, combinado.length - secret.length + 1);
        appendFileSync(arquivo, redigido.slice(0, limite));
        caudasDeLog.set(arquivo, redigido.slice(limite));
      }

      function finalizarLogs(): void {
        for (const [arquivo, cauda] of caudasDeLog) {
          if (cauda.includes(secret)) {
            encontrouSegredoNosLogs = true;
            writeFileSync(leakMarkerPath, 'credential-detected');
          }
          appendFileSync(arquivo, cauda.split(secret).join(marcadorRedacao));
        }
        caudasDeLog.clear();
      }

      function iniciarProcesso(
        comando: string,
        argumentos: readonly string[],
        diretorio: string,
        ambiente: NodeJS.ProcessEnv,
        saidas: readonly [string, string],
      ): ChildOutput {
        const child = spawn(comando, [...argumentos], {
          cwd: diretorio,
          env: ambiente,
          stdio: ['ignore', 'pipe', 'pipe'],
          windowsHide: true,
          detached: process.platform !== 'win32',
        });
        child.stdout?.on('data', (chunk: Buffer) =>
          registrarSaida(saidas[0], chunk.toString('utf8')),
        );
        child.stderr?.on('data', (chunk: Buffer) =>
          registrarSaida(saidas[1], chunk.toString('utf8')),
        );
        const exitou = new Promise<{
          readonly code: number | null;
          readonly sinal: NodeJS.Signals | null;
        }>((resolve) => {
          child.once('exit', (code, sinal) => resolve({ code, sinal }));
          child.once('error', () => resolve({ code: null, sinal: null }));
        });
        const iniciado = { child, exitou };
        processos.push(iniciado);
        return iniciado;
      }

      try {
        await garantirPortaLivre(uiHost, uiPort);
        apiPort = await obterPortaLivre();
        const referencia = dataCivilLocal();
        const ambienteServidor: NodeJS.ProcessEnv = {
          ...process.env,
          Backend__SegredoLocal: secret,
          Backend__CaminhoBanco: databasePath,
          Backend__Porta: String(apiPort),
          VendasLocal__PortaInterface: String(uiPort),
          Backend__ModoAvaliacao: 'false',
        };
        delete ambienteServidor.ASPNETCORE_URLS;
        delete ambienteServidor.DOTNET_URLS;

        async function iniciarApi(
          semBuild: boolean,
          modoAvaliacao = apiModoAvaliacao,
        ): Promise<void> {
          if (apiPort === null) throw new Error('A porta da API local não foi reservada.');
          apiModoAvaliacao = modoAvaliacao;
          const argumentos = [
            'run',
            ...(semBuild ? ['--no-build'] : []),
            '--project',
            apiProject,
            '--no-launch-profile',
          ];
          apiProcesso = iniciarProcesso(
            'dotnet',
            argumentos,
            backendRoot,
            { ...ambienteServidor, Backend__ModoAvaliacao: String(modoAvaliacao) },
            [logFiles[0]!, logFiles[1]!],
          );
          apiIniciada = true;
          await aguardarHttp(`http://${uiHost}:${apiPort}/health`, apiProcesso, 'API .NET');
        }

        function executarComandoSintetico(
          argumentos: readonly string[],
          ambiente: NodeJS.ProcessEnv,
          etapa: string,
        ): string {
          const resultado = spawnSync('dotnet', [...argumentos], {
            cwd: backendRoot,
            env: ambiente,
            encoding: 'utf8',
            windowsHide: true,
            timeout: 180_000,
            maxBuffer: 4 * 1024 * 1024,
          });
          if (resultado.error || resultado.status !== 0) {
            const saida = `${resultado.stdout ?? ''}${resultado.stderr ?? ''}`;
            if (saida.includes(secret)) {
              encontrouSegredoNosLogs = true;
              writeFileSync(leakMarkerPath, 'credential-detected');
            }
            throw new Error(
              `Falha na etapa sintética local: ${etapa}. ${saida.trim() || 'Sem diagnóstico seguro.'}`,
            );
          }
          const saida = `${resultado.stdout ?? ''}${resultado.stderr ?? ''}`;
          if (saida.includes(secret)) {
            encontrouSegredoNosLogs = true;
            writeFileSync(leakMarkerPath, 'credential-detected');
            throw new Error('A saída de processo local continha o marcador de credencial.');
          }
          return resultado.stdout ?? '';
        }

        async function importarLoteSintetico(): Promise<ImportacaoSinteticaE2E> {
          if (apiPort === null || apiProcesso === null) {
            throw new Error('A API local ainda não foi iniciada.');
          }
          const apiParaCarga = apiProcesso;
          await encerrarProcesso(apiParaCarga);
          await aguardarPortaLivre(uiHost, apiPort, 'API .NET para carga sintética');

          const planilha = path.join(runDirectory, 'lote-importado-sintetico.xlsx');
          const backup = path.join(runDirectory, 'sqlite-vazio-sintetico.sqlite');
          const ambienteFixture: NodeJS.ProcessEnv = {
            ...ambienteServidor,
            VENDAS_E2E_FIXTURE_PATH: planilha,
          };
          executarComandoSintetico(
            [
              'test',
              integrationTestsProject,
              '--configuration',
              'Release',
              '--no-restore',
              '--filter',
              'FullyQualifiedName~CriarPlanilhaSinteticaParaE2eLocal',
            ],
            ambienteFixture,
            'geração de planilha de teste',
          );
          if (!existsSync(planilha)) {
            throw new Error('A fixture local não gerou a planilha sintética esperada.');
          }

          const argumentosImportador = [
            'run',
            '--project',
            importerProject,
            '--configuration',
            'Release',
            '--no-restore',
            '--',
          ];
          const previa = executarComandoSintetico(
            [...argumentosImportador, 'previa', planilha],
            ambienteServidor,
            'prévia de planilha sintética',
          );
          const loteId = previa.match(/^LoteId: ([^\r\n]+)$/m)?.[1];
          const digest = previa.match(/^Digest SHA-256: ([A-Fa-f0-9]{64})$/m)?.[1];
          const referenciaImportada = previa.match(/^Referência: (\d{4}-\d{2}-\d{2})$/m)?.[1];
          if (!loteId || !digest || !referenciaImportada) {
            throw new Error('A prévia não retornou a identidade sintética esperada.');
          }

          executarComandoSintetico(
            [...argumentosImportador, 'backup', databasePath, backup],
            ambienteServidor,
            'backup SQLite temporário',
          );
          const aplicacao = executarComandoSintetico(
            [
              ...argumentosImportador,
              'aplicar',
              planilha,
              databasePath,
              backup,
              loteId,
              digest,
              '0',
            ],
            ambienteServidor,
            'aplicação SQLite sintética',
          );
          if (!aplicacao.includes('Lote aplicado')) {
            throw new Error('A carga sintética não confirmou aplicação integral.');
          }
          const consulta = executarComandoSintetico(
            [...argumentosImportador, 'consultar-lote', databasePath, loteId],
            ambienteServidor,
            'consulta de lote sintético',
          );
          if (
            !consulta.includes(`Digest SHA-256: ${digest}`) ||
            !consulta.includes('Revisão confirmada: 1')
          ) {
            throw new Error('A consulta do lote não confirmou o estado SQLite esperado.');
          }

          await iniciarApi(true);
          return { loteId, digest, referencia: referenciaImportada };
        }

        function executarTesteFixtureV2(nomeMetodo: string, ambiente: NodeJS.ProcessEnv): void {
          executarComandoSintetico(
            [
              'test',
              integrationTestsProject,
              '--configuration',
              'Release',
              '--no-restore',
              '--filter',
              `FullyQualifiedName~${nomeMetodo}`,
            ],
            ambiente,
            'preparação de fixture v2 sintética',
          );
        }

        function executarCliV2(...argumentos: readonly string[]): string {
          return executarComandoSintetico(
            [
              'run',
              '--project',
              importerProject,
              '--configuration',
              'Release',
              '--no-restore',
              '--',
              ...argumentos,
            ],
            ambienteServidor,
            `CLI v2: ${argumentos[0] ?? 'comando'}`,
          );
        }

        async function importarSelecaoV2Sintetica(): Promise<SelecaoV2SinteticaE2E> {
          if (apiPort === null || apiProcesso === null) {
            throw new Error('A API local ainda não foi iniciada.');
          }
          await encerrarProcesso(apiProcesso);
          await aguardarPortaLivre(uiHost, apiPort, 'API .NET para aplicação v2 sintética');

          const fonte = path.join(runDirectory, 'origem-v2-sintetica.xlsx');
          const pacote = path.join(runDirectory, 'pacote-v2-sintetico');
          const exportacao = path.join(runDirectory, 'exportacao-v2-sintetica');
          const backup = path.join(runDirectory, 'backup-v2-sintetico.sqlite');
          const sentinela = path.join(runDirectory, 'sentinela-operacional-sintetica.txt');
          writeFileSync(sentinela, 'sentinela sintética não operacional', { flag: 'wx' });
          const ambienteFixture: NodeJS.ProcessEnv = {
            ...ambienteServidor,
            VENDAS_E2E_V2_FONTE: fonte,
            VENDAS_E2E_V2_PACOTE: pacote,
            VENDAS_E2E_V2_VARIACAO: 'principal',
          };
          executarTesteFixtureV2('CriarFonteOriginalSinteticaParaE2eV2', ambienteFixture);
          const hashFonteAntes = createHash('sha256').update(readFileSync(fonte)).digest('hex');
          executarCliV2('preparar-original', fonte, pacote, referencia);
          executarTesteFixtureV2('RevisarPacoteSinteticoParaSelecaoV2E2e', ambienteFixture);
          executarCliV2('exportar-selecao', pacote, exportacao);
          const manifestoPath = path.join(exportacao, 'manifesto.json');
          const manifesto = JSON.parse(readFileSync(manifestoPath, 'utf8')) as {
            readonly digestManifestoSha256: string;
            readonly escopoSelecao: string;
          };
          if (manifesto.escopoSelecao !== 'Parcial' || !manifesto.digestManifestoSha256) {
            throw new Error('A exportação sintética não declarou seleção parcial identificada.');
          }
          const planilha = path.join(exportacao, 'lote-v2.xlsx');
          const previa = executarCliV2('previa', planilha);
          const loteId = previa.match(/^LoteId: ([^\r\n]+)$/m)?.[1];
          const digest = previa.match(/^Digest SHA-256: ([A-Fa-f0-9]{64})$/m)?.[1];
          const referenciaImportada = previa.match(/^Referência: (\d{4}-\d{2}-\d{2})$/m)?.[1];
          if (!loteId || !digest || !referenciaImportada) {
            throw new Error('A prévia do lote v2 sintético não retornou sua identidade.');
          }

          executarCliV2('backup', databasePath, backup);
          const aplicacao = executarCliV2(
            'aplicar',
            planilha,
            databasePath,
            backup,
            loteId,
            digest,
            '0',
            '--manifesto',
            manifestoPath,
          );
          if (!aplicacao.includes('Lote aplicado')) {
            throw new Error('O CLI não confirmou a aplicação v2 sintética.');
          }
          const consulta = executarCliV2('consultar-lote', databasePath, loteId);
          for (const trecho of [
            `Digest SHA-256: ${digest}`,
            'Revisão confirmada: 1',
            'Global/GLOBAL: vendas=1',
            'Aba/ControlePorFora: vendas=1',
            'Aba/PrejuizosParaLancamento2026: vendas=0',
          ]) {
            if (!consulta.includes(trecho))
              throw new Error('A consulta do lote v2 divergiu do fixture esperado.');
          }
          if (createHash('sha256').update(readFileSync(fonte)).digest('hex') !== hashFonteAntes) {
            throw new Error('A fonte original sintética foi alterada durante a preparação.');
          }
          if (readFileSync(sentinela, 'utf8') !== 'sentinela sintética não operacional') {
            throw new Error('A sentinela sintética foi alterada durante a aplicação v2.');
          }

          await iniciarApi(true, true);
          const sessao = await fetch(`http://${uiHost}:${apiPort}/api/v1/sessao`, {
            headers: { Authorization: `Bearer ${secret}` },
          });
          if (!sessao.ok) throw new Error('O host não confirmou a sessão de avaliação sintética.');
          const corpoSessao = (await sessao.json()) as {
            readonly modo: string;
            readonly loteId: string;
            readonly escopoSelecao: string;
          };
          if (
            corpoSessao.modo !== 'Avaliacao' ||
            corpoSessao.loteId !== loteId ||
            corpoSessao.escopoSelecao !== 'Parcial'
          ) {
            throw new Error('A API retornou contexto diferente do lote v2 sintético aplicado.');
          }
          const selecao = {
            loteId,
            digest,
            digestManifesto: manifesto.digestManifestoSha256,
            referencia: referenciaImportada,
            fonteSha256: hashFonteAntes,
          };
          selecaoV2Principal = selecao;
          return selecao;
        }

        async function criarOutraSelecaoV2Sintetica(): Promise<void> {
          if (!selecaoV2Principal) throw new Error('A seleção principal ainda não foi aplicada.');
          if (apiPort === null || apiProcesso === null) {
            throw new Error('A API local ainda não foi iniciada.');
          }
          await encerrarProcesso(apiProcesso);
          await aguardarPortaLivre(uiHost, apiPort, 'API .NET para troca de base sintética');
          const pacote = path.join(runDirectory, 'pacote-v2-alternativo');
          const exportacao = path.join(runDirectory, 'exportacao-v2-alternativa');
          const bancoAlternativo = path.join(runDirectory, 'avaliacao-alternativa.sqlite');
          const backupAlternativo = path.join(runDirectory, 'backup-alternativo.sqlite');
          const manifestoPath = path.join(exportacao, 'manifesto.json');
          const ambienteFixture: NodeJS.ProcessEnv = {
            ...ambienteServidor,
            VENDAS_E2E_V2_FONTE: path.join(runDirectory, 'origem-v2-sintetica.xlsx'),
            VENDAS_E2E_V2_PACOTE: pacote,
            VENDAS_E2E_V2_BANCO: bancoAlternativo,
            VENDAS_E2E_V2_VARIACAO: 'segunda',
          };
          executarCliV2(
            'preparar-original',
            path.join(runDirectory, 'origem-v2-sintetica.xlsx'),
            pacote,
            referencia,
          );
          executarTesteFixtureV2('RevisarPacoteSinteticoParaSelecaoV2E2e', ambienteFixture);
          executarCliV2('exportar-selecao', pacote, exportacao);
          const previa = executarCliV2('previa', path.join(exportacao, 'lote-v2.xlsx'));
          const loteId = previa.match(/^LoteId: ([^\r\n]+)$/m)?.[1];
          const digest = previa.match(/^Digest SHA-256: ([A-Fa-f0-9]{64})$/m)?.[1];
          if (!loteId || !digest) throw new Error('A seleção alternativa não tem identidade.');
          const manifestoAlternativo = JSON.parse(readFileSync(manifestoPath, 'utf8')) as {
            readonly digestManifestoSha256: string;
          };
          if (
            loteId === selecaoV2Principal.loteId ||
            digest === selecaoV2Principal.digest ||
            manifestoAlternativo.digestManifestoSha256 === selecaoV2Principal.digestManifesto
          ) {
            throw new Error('A seleção alternativa não gerou uma identidade independente.');
          }
          const bancoPrincipalAntes = executarCliV2(
            'consultar-lote',
            databasePath,
            selecaoV2Principal.loteId,
          );
          executarTesteFixtureV2('InicializarBancoVazioSinteticoParaE2eV2', ambienteFixture);
          executarCliV2('backup', bancoAlternativo, backupAlternativo);
          executarCliV2(
            'aplicar',
            path.join(exportacao, 'lote-v2.xlsx'),
            bancoAlternativo,
            backupAlternativo,
            loteId,
            digest,
            '0',
            '--manifesto',
            manifestoPath,
          );
          const consulta = executarCliV2('consultar-lote', bancoAlternativo, loteId);
          if (
            !consulta.includes(`Digest SHA-256: ${digest}`) ||
            !consulta.includes('Revisão confirmada: 1')
          ) {
            throw new Error('A base alternativa não confirmou seu lote sintético independente.');
          }
          const bancoPrincipalDepois = executarCliV2(
            'consultar-lote',
            databasePath,
            selecaoV2Principal.loteId,
          );
          if (bancoPrincipalDepois !== bancoPrincipalAntes) {
            throw new Error('A aplicação alternativa alterou o registro do lote principal.');
          }
          const fonte = path.join(runDirectory, 'origem-v2-sintetica.xlsx');
          if (
            createHash('sha256').update(readFileSync(fonte)).digest('hex') !==
            selecaoV2Principal.fonteSha256
          ) {
            throw new Error('A seleção alternativa alterou a fonte sintética original.');
          }
          if (existsSync(`${bancoAlternativo}-wal`) || existsSync(`${bancoAlternativo}-shm`)) {
            throw new Error(
              'A verificação da base alternativa deixou arquivos SQLite auxiliares abertos.',
            );
          }
          const conteudoSentinela = path.join(runDirectory, 'sentinela-operacional-sintetica.txt');
          if (
            !existsSync(conteudoSentinela) ||
            readFileSync(conteudoSentinela, 'utf8') !== 'sentinela sintética não operacional'
          ) {
            throw new Error('A sentinela operacional sintética desapareceu.');
          }
          await iniciarApi(true);
        }

        await iniciarApi(false);

        const cli = iniciarProcesso(
          process.execPath,
          [
            '-r',
            './start-local.cjs',
            './node_modules/@angular/cli/bin/ng.js',
            'serve',
            '--configuration',
            'local',
            '--host',
            uiHost,
            '--port',
            String(uiPort),
          ],
          frontendRoot,
          ambienteServidor,
          [logFiles[2]!, logFiles[3]!],
        );
        cliIniciado = true;
        await aguardarHttp(`http://${uiHost}:${uiPort}/`, cli, 'Angular CLI local');

        const stack: LocalStack = {
          baseURL: `http://${uiHost}:${uiPort}`,
          apiURL: `http://${uiHost}:${apiPort}`,
          databasePath,
          reference: referencia,
          runId,
          logFiles,
          importarLoteSintetico,
          importarSelecaoV2Sintetica,
          criarOutraSelecaoV2Sintetica,
          resetDatabase: async () => {
            if (apiPort === null || apiProcesso === null) {
              throw new Error('A API local ainda não foi iniciada.');
            }
            await encerrarProcesso(apiProcesso);
            await aguardarPortaLivre(uiHost, apiPort, 'API .NET para reinicialização do SQLite');
            for (const sufixo of ['', '-wal', '-shm']) {
              const caminho = `${databasePath}${sufixo}`;
              if (existsSync(caminho)) rmSync(caminho, { force: true });
            }
            await iniciarApi(true, false);
          },
          restartApi: async () => {
            if (apiPort === null || apiProcesso === null) {
              throw new Error('A API local ainda não foi iniciada.');
            }
            await encerrarProcesso(apiProcesso);
            await aguardarPortaLivre(uiHost, apiPort, 'API .NET');
            await iniciarApi(true);
          },
          stopApi: async () => {
            if (apiPort === null || apiProcesso === null) {
              throw new Error('A API local ainda não foi iniciada.');
            }
            await encerrarProcesso(apiProcesso);
            await aguardarPortaLivre(uiHost, apiPort, 'API .NET');
          },
          apiRequest: (requestPath, init = {}) => {
            const headers = new Headers(init.headers);
            headers.set('Authorization', `Bearer ${secret}`);
            return fetch(new URL(requestPath, `http://${uiHost}:${apiPort}`), {
              ...init,
              headers,
            });
          },
          logsSemSegredo: () => {
            if (encontrouSegredoNosLogs || readFileSync(leakMarkerPath, 'utf8') !== 'clean') {
              return false;
            }
            if ([...caudasDeLog.values()].some((cauda) => cauda.includes(secret))) return false;
            return logFiles.every((arquivo) => !readFileSync(arquivo, 'utf8').includes(secret));
          },
          dadosSemSegredo: (valor) => !valor.includes(secret),
          lerLogs: () => logFiles.map((arquivo) => readFileSync(arquivo, 'utf8')).join('\n'),
        };

        await use(stack);
      } finally {
        let falhaLimpeza: unknown;
        try {
          await encerrarProcessos(processos);
          const falhasPortas: string[] = [];
          if (cliIniciado) {
            try {
              await aguardarPortaLivre(uiHost, uiPort, 'Angular CLI local');
            } catch (erro) {
              falhasPortas.push(erro instanceof Error ? erro.message : 'Porta da UI ocupada.');
            }
          }
          if (apiIniciada && apiPort !== null) {
            try {
              await aguardarPortaLivre(uiHost, apiPort, 'API .NET');
            } catch (erro) {
              falhasPortas.push(erro instanceof Error ? erro.message : 'Porta da API ocupada.');
            }
          }
          if (falhasPortas.length) throw new Error(falhasPortas.join(' '));
        } catch (erro) {
          falhaLimpeza = erro;
        } finally {
          finalizarLogs();
          if (encontrouSegredoNosLogs) writeFileSync(leakMarkerPath, 'credential-detected');
          if (existsSync(runDirectory)) rmSync(runDirectory, { recursive: true, force: true });
        }
        if (falhaLimpeza) throw falhaLimpeza;
        if (encontrouSegredoNosLogs) {
          throw new Error('A saída de processo local continha o marcador de credencial.');
        }
      }
    },
    { scope: 'worker', timeout: 240_000 },
  ],
});

async function garantirPortaLivre(host: string, port: number): Promise<void> {
  const probe = net.createServer();
  try {
    await new Promise<void>((resolve, reject) => {
      probe.once('error', reject);
      probe.listen(port, host, () => resolve());
    });
  } catch {
    throw new Error(
      `A porta local ${port} já está ocupada; o E2E não reutiliza servidores de terceiros.`,
    );
  } finally {
    if (probe.listening) await new Promise<void>((resolve) => probe.close(() => resolve()));
  }
}

async function obterPortaLivre(): Promise<number> {
  const probe = net.createServer();
  await new Promise<void>((resolve, reject) => {
    probe.once('error', reject);
    probe.listen(0, uiHost, () => resolve());
  });
  const address = probe.address();
  if (!address || typeof address === 'string') {
    await new Promise<void>((resolve) => probe.close(() => resolve()));
    throw new Error('Não foi possível alocar uma porta temporária para a API local.');
  }
  const port = address.port;
  await new Promise<void>((resolve) => probe.close(() => resolve()));
  return port;
}

function dataCivilLocal(): string {
  const agora = new Date();
  const ano = String(agora.getFullYear()).padStart(4, '0');
  const mes = String(agora.getMonth() + 1).padStart(2, '0');
  const dia = String(agora.getDate()).padStart(2, '0');
  return `${ano}-${mes}-${dia}`;
}

async function aguardarHttp(url: string, processo: ChildOutput, nome: string): Promise<void> {
  const limite = Date.now() + startupTimeoutMs;
  while (Date.now() < limite) {
    const encerrou = await Promise.race([
      processo.exitou.then((resultado) => ({ resultado })),
      new Promise<null>((resolve) => setTimeout(() => resolve(null), 200)),
    ]);
    if (encerrou) throw new Error(`${nome} encerrou antes de ficar pronto.`);
    try {
      const response = await fetch(url);
      if (response.ok) return;
    } catch {
      // A porta continua em inicialização; não imprimir resposta nem configuração.
    }
  }
  throw new Error(`${nome} não ficou pronto dentro do limite de inicialização.`);
}

async function encerrarProcessos(processos: readonly ChildOutput[]): Promise<void> {
  for (const processo of [...processos].reverse()) await encerrarProcesso(processo);
}

async function encerrarProcesso(processo: ChildOutput): Promise<void> {
  if (processo.child.exitCode !== null || processo.child.signalCode !== null) return;
  const pid = processo.child.pid;
  if (!pid) return;

  if (process.platform === 'win32') {
    spawnSync('taskkill.exe', ['/PID', String(pid), '/T', '/F'], {
      stdio: 'ignore',
      windowsHide: true,
    });
  } else {
    try {
      process.kill(-pid, 'SIGTERM');
    } catch {
      processo.child.kill('SIGTERM');
    }
  }

  const encerrou = await Promise.race([
    processo.exitou.then(() => true),
    new Promise<boolean>((resolve) => setTimeout(() => resolve(false), 5_000)),
  ]);
  if (encerrou) return;

  if (process.platform === 'win32') processo.child.kill();
  else {
    try {
      process.kill(-pid, 'SIGKILL');
    } catch {
      processo.child.kill('SIGKILL');
    }
  }
  await processo.exitou;
}

async function aguardarPortaLivre(host: string, port: number, nome: string): Promise<void> {
  const limite = Date.now() + 10_000;
  while (Date.now() < limite) {
    try {
      await garantirPortaLivre(host, port);
      return;
    } catch {
      await new Promise((resolve) => setTimeout(resolve, 100));
    }
  }
  throw new Error(`${nome} não liberou a porta ${port} durante a limpeza da fixture.`);
}
