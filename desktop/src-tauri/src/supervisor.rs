use crate::ipc::{MetodoHttp, PedidoIpc, RespostaIpc, mapear_pedido};
use crate::job::{JobObject, spawn_suspenso_no_job};
use base64::{Engine as _, engine::general_purpose::STANDARD};
use std::env;
use std::ffi::{OsStr, OsString};
use std::io::{self, BufRead, BufReader, Write};
use std::path::{Path, PathBuf};
use std::process::{Child, ChildStderr, ChildStdin, ChildStdout, Command, Stdio};
use std::sync::mpsc::{self, Receiver, RecvTimeoutError};
#[cfg(test)]
use std::sync::{Arc, Mutex};
use std::thread;
use std::time::{Duration, Instant};
use zeroize::Zeroizing;

const API_EXECUTAVEL: &str = "VendasEmAberto.Api.exe";
const CAMINHO_RECURSO_API: [&str; 3] = ["backend", "api", API_EXECUTAVEL];
const PORTA_API: &str = "5070";
const VERSAO_PROTOCOLO: u64 = 1;
const PRAZO_PRONTIDAO: Duration = Duration::from_secs(30);
const URL_SESSAO_API: &str = "http://127.0.0.1:5070/api/v1/sessao";
const URL_BASE_API: &str = "http://127.0.0.1:5070";

#[derive(Clone, Copy, Debug, Eq, PartialEq)]
pub enum EstadoSupervisor {
    AguardandoBackend,
    Pronto,
    Encerrando,
    Encerrado,
    Erro,
}

pub struct ApiSupervisionada {
    pub(crate) processo: Child,
    job: JobObject,
    pub(crate) entrada: Option<ChildStdin>,
    linhas_saida: Receiver<io::Result<String>>,
    segredo: Zeroizing<String>,
    nonce: Zeroizing<String>,
    pronta: bool,
    sessao_validada: bool,
    estado: EstadoSupervisor,
    #[cfg(test)]
    linhas_capturadas: Arc<Mutex<Vec<String>>>,
}

impl ApiSupervisionada {
    pub fn estado(&mut self) -> EstadoSupervisor {
        let _ = self.verificar_processo_vivo();
        self.estado
    }

    pub fn pode_encaminhar(&mut self) -> bool {
        self.estado == EstadoSupervisor::Pronto
            && self.sessao_validada
            && self.verificar_processo_vivo().unwrap_or(false)
            && self.estado == EstadoSupervisor::Pronto
    }

    pub fn id_processo(&self) -> u32 {
        self.processo.id()
    }

    pub fn entrada(&mut self) -> Option<ChildStdin> {
        self.entrada.take()
    }

    pub fn nonce(&self) -> &str {
        self.nonce.as_str()
    }

    pub fn aguardar_prontidao(&mut self) -> io::Result<()> {
        self.aguardar_prontidao_com_prazo(PRAZO_PRONTIDAO)
    }

    fn aguardar_prontidao_com_prazo(&mut self, prazo: Duration) -> io::Result<()> {
        if self.estado != EstadoSupervisor::AguardandoBackend {
            return Err(erro_prontidao());
        }
        let limite = Instant::now() + prazo;
        loop {
            if !self.verificar_processo_vivo()? {
                return Err(erro_prontidao());
            }

            let agora = Instant::now();
            if agora >= limite {
                self.invalidar();
                return Err(erro_prontidao());
            }

            let espera = (limite - agora).min(Duration::from_millis(100));
            match self.linhas_saida.recv_timeout(espera) {
                Ok(Ok(linha)) => match validar_marcador_prontidao(&linha, self.nonce.as_str()) {
                    ResultadoMarcador::Ignorar => {}
                    ResultadoMarcador::Pronto => {
                        if !self.verificar_processo_vivo()? {
                            return Err(erro_prontidao());
                        }
                        self.pronta = true;
                        return Ok(());
                    }
                    ResultadoMarcador::Invalido => {
                        self.invalidar();
                        return Err(erro_prontidao());
                    }
                },
                Ok(Err(_)) | Err(RecvTimeoutError::Disconnected) => {
                    self.invalidar();
                    return Err(erro_prontidao());
                }
                Err(RecvTimeoutError::Timeout) => {}
            }
        }
    }

    pub async fn consultar_sessao(&mut self) -> io::Result<serde_json::Value> {
        if !self.pronta || self.estado != EstadoSupervisor::AguardandoBackend {
            self.sessao_validada = false;
            return Err(erro_sessao());
        }
        if !self.verificar_processo_vivo()? {
            return Err(erro_sessao());
        }
        self.sessao_validada = false;

        let cliente = match reqwest::Client::builder()
            .no_proxy()
            .redirect(reqwest::redirect::Policy::none())
            .retry(reqwest::retry::never())
            .timeout(PRAZO_PRONTIDAO)
            .build()
        {
            Ok(cliente) => cliente,
            Err(_) => {
                self.marcar_erro();
                return Err(erro_sessao());
            }
        };
        let resposta = match cliente
            .get(URL_SESSAO_API)
            .bearer_auth(self.segredo.as_str())
            .send()
            .await
        {
            Ok(resposta) => resposta,
            Err(_) => {
                self.marcar_erro();
                return Err(erro_sessao());
            }
        };
        if !resposta.status().is_success() {
            self.marcar_erro();
            return Err(erro_sessao());
        }

        let bytes = match resposta.bytes().await {
            Ok(bytes) => bytes,
            Err(_) => {
                self.marcar_erro();
                return Err(erro_sessao());
            }
        };
        let sessao: serde_json::Value = match serde_json::from_slice(&bytes) {
            Ok(sessao) => sessao,
            Err(_) => {
                self.marcar_erro();
                return Err(erro_sessao());
            }
        };
        if sessao.get("modo").and_then(serde_json::Value::as_str) != Some("Local")
            || !self.verificar_processo_vivo()?
        {
            self.marcar_erro();
            return Err(erro_sessao());
        }

        self.sessao_validada = true;
        self.estado = EstadoSupervisor::Pronto;
        Ok(sessao)
    }

    /// Forwards exactly one allowlisted request through the authenticated local client.
    /// A transport failure is returned as indeterminate; it never retries or replays writes.
    pub async fn encaminhar(&mut self, pedido: PedidoIpc) -> io::Result<RespostaIpc> {
        self.encaminhar_com_prazo(pedido, PRAZO_PRONTIDAO).await
    }

    async fn encaminhar_com_prazo(
        &mut self,
        pedido: PedidoIpc,
        prazo: Duration,
    ) -> io::Result<RespostaIpc> {
        if !self.pode_encaminhar() {
            return Err(erro_sessao());
        }
        let requisicao = mapear_pedido(&pedido).map_err(|_| erro_requisicao_ipc())?;
        let cliente = reqwest::Client::builder()
            .no_proxy()
            .redirect(reqwest::redirect::Policy::none())
            .retry(reqwest::retry::never())
            .timeout(prazo)
            .build()
            .map_err(|_| erro_requisicao_ipc())?;
        let url = format!("{URL_BASE_API}{}", requisicao.caminho);
        let metodo = match requisicao.metodo {
            MetodoHttp::Get => reqwest::Method::GET,
            MetodoHttp::Post => reqwest::Method::POST,
            MetodoHttp::Put => reqwest::Method::PUT,
        };
        let mut builder = cliente
            .request(metodo, url)
            .bearer_auth(self.segredo.as_str());
        if let Some(corpo) = requisicao.corpo {
            builder = builder
                .header(reqwest::header::CONTENT_TYPE, "application/json")
                .body(corpo);
        }

        // Intentionally one send: response loss after a write is indeterminate and must not replay.
        let resposta = builder.send().await.map_err(|_| erro_sessao())?;
        let status = resposta.status().as_u16();
        let corpo = resposta.text().await.map_err(|_| erro_sessao())?;
        if !self.pode_encaminhar() {
            return Err(erro_sessao());
        }
        Ok(RespostaIpc { status, corpo })
    }

    pub fn sessao_validada(&mut self) -> bool {
        if !self.verificar_processo_vivo().unwrap_or(false) {
            self.sessao_validada = false;
        }
        self.sessao_validada
    }

    fn verificar_processo_vivo(&mut self) -> io::Result<bool> {
        match self.processo.try_wait() {
            Ok(Some(_)) => {
                self.pronta = false;
                self.sessao_validada = false;
                self.estado = EstadoSupervisor::Erro;
                Ok(false)
            }
            Ok(None) => Ok(true),
            Err(_) => {
                self.pronta = false;
                self.sessao_validada = false;
                self.estado = EstadoSupervisor::Erro;
                Err(erro_prontidao())
            }
        }
    }

    fn invalidar(&mut self) {
        self.pronta = false;
        self.sessao_validada = false;
        self.estado = EstadoSupervisor::Erro;
        let _ = self.job.terminar();
        let _ = self.processo.wait();
    }

    fn marcar_erro(&mut self) {
        self.pronta = false;
        self.sessao_validada = false;
        self.estado = EstadoSupervisor::Erro;
    }

    fn encerrar_graciosamente(&mut self) {
        self.estado = EstadoSupervisor::Encerrando;
        if matches!(self.processo.try_wait(), Ok(Some(_))) {
            self.pronta = false;
            self.sessao_validada = false;
            self.estado = EstadoSupervisor::Encerrado;
            return;
        }

        if let Some(mut entrada) = self.entrada.take() {
            let shutdown = format!(
                "{{\"version\":1,\"type\":\"shutdown\",\"nonce\":\"{}\"}}\n",
                self.nonce.as_str()
            );
            let _ = entrada.write_all(shutdown.as_bytes());
            let _ = entrada.flush();
        }

        let limite = Instant::now() + Duration::from_secs(10);
        while Instant::now() < limite {
            if matches!(self.processo.try_wait(), Ok(Some(_))) {
                self.pronta = false;
                self.sessao_validada = false;
                self.estado = EstadoSupervisor::Encerrado;
                return;
            }
            thread::sleep(Duration::from_millis(50));
        }

        self.pronta = false;
        self.sessao_validada = false;
        if self.processo.try_wait().ok().flatten().is_none() {
            let _ = self.job.terminar();
            let _ = self.processo.wait();
        }
        self.estado = EstadoSupervisor::Encerrado;
    }
}

impl Drop for ApiSupervisionada {
    fn drop(&mut self) {
        self.encerrar_graciosamente();
    }
}

pub fn resolver_executavel_api(diretorio_recursos: &Path) -> io::Result<PathBuf> {
    if !diretorio_recursos.is_absolute() {
        return Err(erro_configuracao());
    }
    let raiz = diretorio_recursos
        .canonicalize()
        .map_err(|_| erro_configuracao())?;

    let candidato = CAMINHO_RECURSO_API
        .iter()
        .fold(raiz.clone(), |caminho, parte| caminho.join(parte));
    let absoluto = candidato.canonicalize().map_err(|_| erro_configuracao())?;
    if !absoluto.is_absolute() || !absoluto.is_file() || !absoluto.starts_with(raiz) {
        return Err(erro_configuracao());
    }

    Ok(absoluto)
}

pub fn iniciar_api(diretorio_recursos: &Path) -> io::Result<ApiSupervisionada> {
    let executavel = resolver_executavel_api(diretorio_recursos)?;
    let caminho_banco = crate::dados::resolver_caminho_banco_piloto()?;
    crate::backup::salvaguardar_banco_existente(diretorio_recursos, &caminho_banco)?;
    iniciar_api_por_executavel(&executavel, &caminho_banco)
}

pub(crate) fn iniciar_api_por_executavel(
    executavel: &Path,
    caminho_banco: &Path,
) -> io::Result<ApiSupervisionada> {
    let executavel = executavel.canonicalize().map_err(|_| erro_configuracao())?;
    let pai_banco = caminho_banco.parent().ok_or_else(erro_configuracao)?;
    if !executavel.is_absolute()
        || !executavel.is_file()
        || !caminho_banco.is_absolute()
        || !pai_banco.is_dir()
        || caminho_banco.is_dir()
    {
        return Err(erro_configuracao());
    }

    let segredo = segredo_efemero()?;
    let nonce = nonce_supervisao()?;
    let ambiente = env::vars_os().collect::<Vec<_>>();
    let comando = construir_comando(&executavel, caminho_banco, &segredo, &ambiente)?;
    iniciar_comando(comando, segredo, nonce)
}

fn iniciar_comando(
    mut comando: Command,
    segredo: Zeroizing<String>,
    nonce: Zeroizing<String>,
) -> io::Result<ApiSupervisionada> {
    let (processo, job) = spawn_suspenso_no_job(&mut comando).map_err(|_| erro_spawn())?;
    drop(comando);
    let nonce_para_inicio = nonce.to_string();
    let mut api = montar_api_supervisionada(processo, job, segredo, nonce)?;
    let Some(mut entrada) = api.entrada.take() else {
        api.invalidar();
        return Err(erro_canal());
    };
    let inicio =
        format!("{{\"version\":1,\"type\":\"start\",\"nonce\":\"{nonce_para_inicio}\"}}\n");
    if entrada.write_all(inicio.as_bytes()).is_err() || entrada.flush().is_err() {
        api.invalidar();
        return Err(erro_canal());
    }
    api.entrada = Some(entrada);
    Ok(api)
}

fn montar_api_supervisionada(
    mut processo: Child,
    job: JobObject,
    segredo: Zeroizing<String>,
    nonce: Zeroizing<String>,
) -> io::Result<ApiSupervisionada> {
    let Some(entrada) = processo.stdin.take() else {
        terminar_processo(&mut processo);
        return Err(erro_canal());
    };
    let Some(saida) = processo.stdout.take() else {
        terminar_processo(&mut processo);
        return Err(erro_canal());
    };
    let Some(diagnosticos) = processo.stderr.take() else {
        terminar_processo(&mut processo);
        return Err(erro_canal());
    };

    let (linhas_saida, receptor_saida) = mpsc::channel();
    #[cfg(test)]
    let linhas_capturadas = Arc::new(Mutex::new(Vec::new()));
    #[cfg(test)]
    let captura_thread = Arc::clone(&linhas_capturadas);
    #[cfg(test)]
    thread::spawn(move || encaminhar_linhas(saida, linhas_saida, captura_thread));
    #[cfg(not(test))]
    thread::spawn(move || encaminhar_linhas(saida, linhas_saida));
    thread::spawn(move || drenar_diagnosticos(diagnosticos));

    Ok(ApiSupervisionada {
        processo,
        job,
        entrada: Some(entrada),
        linhas_saida: receptor_saida,
        segredo,
        nonce,
        pronta: false,
        sessao_validada: false,
        estado: EstadoSupervisor::AguardandoBackend,
        #[cfg(test)]
        linhas_capturadas,
    })
}

enum ResultadoMarcador {
    Ignorar,
    Pronto,
    Invalido,
}

fn validar_marcador_prontidao(linha: &str, nonce_esperado: &str) -> ResultadoMarcador {
    let Ok(mensagem) = serde_json::from_str::<serde_json::Value>(linha) else {
        if linha.contains("\"type\"") && linha.contains("\"ready\"") {
            return ResultadoMarcador::Invalido;
        }
        return ResultadoMarcador::Ignorar;
    };

    if mensagem.get("type").and_then(serde_json::Value::as_str) != Some("ready") {
        return ResultadoMarcador::Ignorar;
    }

    if mensagem.get("version").and_then(serde_json::Value::as_u64) == Some(VERSAO_PROTOCOLO)
        && mensagem.get("nonce").and_then(serde_json::Value::as_str) == Some(nonce_esperado)
    {
        ResultadoMarcador::Pronto
    } else {
        ResultadoMarcador::Invalido
    }
}

#[cfg(test)]
fn encaminhar_linhas(
    saida: ChildStdout,
    emissor: mpsc::Sender<io::Result<String>>,
    capturadas: Arc<Mutex<Vec<String>>>,
) {
    for linha in BufReader::new(saida).lines() {
        if let Ok(ref texto) = linha
            && let Ok(mut linhas) = capturadas.lock()
        {
            linhas.push(texto.clone());
        }
        if emissor.send(linha).is_err() {
            break;
        }
    }
}

#[cfg(not(test))]
fn encaminhar_linhas(saida: ChildStdout, emissor: mpsc::Sender<io::Result<String>>) {
    for linha in BufReader::new(saida).lines() {
        if emissor.send(linha).is_err() {
            break;
        }
    }
}

fn drenar_diagnosticos(mut diagnosticos: ChildStderr) {
    let _ = io::copy(&mut diagnosticos, &mut io::sink());
}

fn construir_comando(
    executavel: &Path,
    caminho_banco: &Path,
    segredo: &str,
    ambiente_inicial: &[(OsString, OsString)],
) -> io::Result<Command> {
    let system_root = ambiente_inicial
        .iter()
        .find(|(nome, _)| nome.eq_ignore_ascii_case(OsStr::new("SystemRoot")))
        .map(|(_, valor)| valor.clone())
        .ok_or_else(erro_ambiente)?;
    let system_root_texto = system_root.to_string_lossy();
    let caminho_sistema = format!("{system_root_texto};{system_root_texto}\\System32");
    let diretorio_executavel = executavel.parent().ok_or_else(erro_configuracao)?;

    let mut comando = Command::new(executavel);
    comando
        .current_dir(diretorio_executavel)
        .env_clear()
        .env("SystemRoot", &system_root)
        .env("WINDIR", &system_root)
        .env("PATH", caminho_sistema)
        .env("DOTNET_ENVIRONMENT", "Production")
        .env("ASPNETCORE_ENVIRONMENT", "Production")
        .env("Backend__ModoDesktop", "true")
        .env("Backend__ModoAvaliacao", "false")
        .env("Backend__Porta", PORTA_API)
        .env("Backend__CaminhoBanco", caminho_banco)
        .env("Backend__SegredoLocal", segredo)
        .stdin(Stdio::piped())
        .stdout(Stdio::piped())
        .stderr(Stdio::piped());

    Ok(comando)
}

fn segredo_efemero() -> io::Result<Zeroizing<String>> {
    let mut bytes = Zeroizing::new([0_u8; 32]);
    getrandom::fill(&mut *bytes).map_err(|_| erro_segredo())?;
    Ok(Zeroizing::new(STANDARD.encode(&*bytes)))
}

fn nonce_supervisao() -> io::Result<Zeroizing<String>> {
    let mut bytes = Zeroizing::new([0_u8; 32]);
    getrandom::fill(&mut *bytes).map_err(|_| erro_segredo())?;
    Ok(Zeroizing::new(STANDARD.encode(&*bytes)))
}

fn terminar_processo(processo: &mut Child) {
    let _ = processo.kill();
    let _ = processo.wait();
}

fn erro_configuracao() -> io::Error {
    io::Error::new(
        io::ErrorKind::InvalidInput,
        "Configuração do supervisor inválida.",
    )
}

fn erro_ambiente() -> io::Error {
    io::Error::new(
        io::ErrorKind::NotFound,
        "Ambiente Windows indisponível para o supervisor.",
    )
}

fn erro_spawn() -> io::Error {
    io::Error::other("Não foi possível iniciar o backend desktop.")
}

fn erro_canal() -> io::Error {
    io::Error::other("Não foi possível estabelecer o canal privado do backend.")
}

fn erro_segredo() -> io::Error {
    io::Error::other("Não foi possível gerar a credencial efêmera do backend.")
}

fn erro_prontidao() -> io::Error {
    io::Error::other("O backend desktop não comprovou prontidão vinculada ao processo.")
}

fn erro_sessao() -> io::Error {
    io::Error::other("Não foi possível validar a sessão local do backend desktop.")
}

fn erro_requisicao_ipc() -> io::Error {
    io::Error::new(io::ErrorKind::InvalidInput, "Operação IPC não autorizada.")
}

#[cfg(test)]
pub(crate) static LOCK_PORTA_API: std::sync::Mutex<()> = std::sync::Mutex::new(());

#[cfg(test)]
pub(crate) fn lock_porta_api() -> std::sync::MutexGuard<'static, ()> {
    LOCK_PORTA_API
        .lock()
        .unwrap_or_else(std::sync::PoisonError::into_inner)
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::io::Read;
    use std::net::{IpAddr, Ipv4Addr, SocketAddr, TcpListener, TcpStream};
    use std::process::ExitStatus;
    use std::sync::mpsc;
    use std::thread;
    use std::time::{Duration, Instant};

    #[test]
    fn executavel_de_recurso_e_absoluto_e_nao_aceita_raiz_relativa() {
        let raiz = std::env::temp_dir().join(format!("desktop-resource-{}", std::process::id()));
        let executavel = raiz.join("backend").join("api").join(API_EXECUTAVEL);
        std::fs::create_dir_all(executavel.parent().expect("diretório API"))
            .expect("criar diretório sintético");
        std::fs::write(&executavel, b"synthetic resource").expect("criar arquivo sintético");

        let resolvido = resolver_executavel_api(&raiz).expect("resolver recurso absoluto");
        assert!(resolvido.is_absolute());
        assert!(resolvido.is_file());
        assert!(resolver_executavel_api(Path::new("resources")).is_err());

        let _ = std::fs::remove_dir_all(raiz);
    }

    #[test]
    fn marcador_de_prontidao_exige_versao_e_nonce_da_execucao_corrente() {
        let nonce = STANDARD.encode([0x2a_u8; 32]);
        let pronto = format!("{{\"version\":1,\"type\":\"ready\",\"nonce\":\"{nonce}\"}}");
        let nonce_alheio = STANDARD.encode([0x2b_u8; 32]);
        let marcador_alheio =
            format!("{{\"version\":1,\"type\":\"ready\",\"nonce\":\"{nonce_alheio}\"}}");

        assert!(matches!(
            validar_marcador_prontidao(&pronto, &nonce),
            ResultadoMarcador::Pronto
        ));
        assert!(matches!(
            validar_marcador_prontidao(&marcador_alheio, &nonce),
            ResultadoMarcador::Invalido
        ));
        assert!(matches!(
            validar_marcador_prontidao(
                "{\"version\":2,\"type\":\"ready\",\"nonce\":\"x\"}",
                &nonce
            ),
            ResultadoMarcador::Invalido
        ));
        assert!(matches!(
            validar_marcador_prontidao("info: Microsoft.Hosting.Lifetime", &nonce),
            ResultadoMarcador::Ignorar
        ));
    }

    #[test]
    fn filho_lento_expira_e_e_encerrado_sem_consulta_http() {
        let mut comando = Command::new("powershell.exe");
        comando
            .args([
                "-NoProfile",
                "-NonInteractive",
                "-Command",
                "Start-Sleep -Seconds 10",
            ])
            .stdin(Stdio::piped())
            .stdout(Stdio::piped())
            .stderr(Stdio::piped());
        let (processo, job) = spawn_suspenso_no_job(&mut comando)
            .expect("iniciar filho sintético lento no Job Object");
        let mut api = montar_api_supervisionada(
            processo,
            job,
            Zeroizing::new(STANDARD.encode([0x5a_u8; 32])),
            Zeroizing::new(STANDARD.encode([0xa5_u8; 32])),
        )
        .expect("supervisionar filho sintético lento");

        assert!(
            api.aguardar_prontidao_com_prazo(Duration::from_millis(100))
                .is_err()
        );
        assert!(!api.pronta);
        assert!(
            api.processo
                .try_wait()
                .expect("consultar filho lento")
                .is_some()
        );
        assert!(!api.sessao_validada());
    }

    #[test]
    fn marcador_invalido_encerra_filho_e_bloqueia_validacao_de_sessao() {
        let nonce_inesperado = STANDARD.encode([0x77_u8; 32]);
        let comando = format!(
            "Write-Output '{{\"version\":1,\"type\":\"ready\",\"nonce\":\"{nonce_inesperado}\"}}'; Start-Sleep -Seconds 10"
        );
        let mut cmd = Command::new("powershell.exe");
        cmd.args(["-NoProfile", "-NonInteractive", "-Command", &comando])
            .stdin(Stdio::piped())
            .stdout(Stdio::piped())
            .stderr(Stdio::piped());
        let (processo, job) = spawn_suspenso_no_job(&mut cmd)
            .expect("iniciar filho sintético com marcador inválido no Job Object");
        let mut api = montar_api_supervisionada(
            processo,
            job,
            Zeroizing::new(STANDARD.encode([0x5a_u8; 32])),
            Zeroizing::new(STANDARD.encode([0xa5_u8; 32])),
        )
        .expect("supervisionar filho sintético");

        assert!(
            api.aguardar_prontidao_com_prazo(Duration::from_secs(2))
                .is_err()
        );
        assert!(!api.pronta);
        assert!(
            api.processo
                .try_wait()
                .expect("consultar filho inválido")
                .is_some()
        );
        assert!(!api.sessao_validada());
    }

    #[test]
    fn filho_que_encerrou_antes_do_marcador_invalida_a_sessao() {
        let mut comando = Command::new("cmd.exe");
        comando
            .args(["/C", "exit 0"])
            .stdin(Stdio::piped())
            .stdout(Stdio::piped())
            .stderr(Stdio::piped());
        let (processo, job) = spawn_suspenso_no_job(&mut comando)
            .expect("iniciar filho sintético encerrado no Job Object");
        let mut api = montar_api_supervisionada(
            processo,
            job,
            Zeroizing::new(STANDARD.encode([0x5a_u8; 32])),
            Zeroizing::new(STANDARD.encode([0xa5_u8; 32])),
        )
        .expect("supervisionar filho encerrado");
        let _ = api.processo.wait().expect("aguardar encerramento do filho");
        api.pronta = true;
        api.sessao_validada = true;

        assert!(
            api.aguardar_prontidao_com_prazo(Duration::from_secs(1))
                .is_err()
        );
        assert!(!api.pronta);
        assert!(!api.sessao_validada);
        assert_eq!(api.estado(), EstadoSupervisor::Erro);
        assert!(!api.pode_encaminhar());
    }

    #[test]
    fn queda_do_backend_apos_sessao_bloqueia_novos_encaminhamentos_sem_retry() {
        let mut comando = Command::new("powershell.exe");
        comando
            .args([
                "-NoProfile",
                "-NonInteractive",
                "-Command",
                "Start-Sleep -Seconds 60",
            ])
            .stdin(Stdio::piped())
            .stdout(Stdio::piped())
            .stderr(Stdio::piped());
        let (processo, job) = spawn_suspenso_no_job(&mut comando)
            .expect("iniciar filho sintético para teste de queda");
        let mut api = montar_api_supervisionada(
            processo,
            job,
            Zeroizing::new(STANDARD.encode([0x5a_u8; 32])),
            Zeroizing::new(STANDARD.encode([0xa5_u8; 32])),
        )
        .expect("montar supervisor sintético");

        assert_eq!(api.estado(), EstadoSupervisor::AguardandoBackend);
        api.pronta = true;
        api.sessao_validada = true;
        api.estado = EstadoSupervisor::Pronto;
        assert!(api.pode_encaminhar());

        api.processo.kill().expect("simular queda do filho próprio");
        let _ = api.processo.wait().expect("aguardar queda sintética");

        assert_eq!(api.estado(), EstadoSupervisor::Erro);
        assert!(!api.pode_encaminhar());
        assert!(!api.sessao_validada());
    }

    #[test]
    fn falha_de_validacao_da_sessao_transiciona_para_erro_sem_retentativa() {
        let mut comando = Command::new("powershell.exe");
        comando
            .args([
                "-NoProfile",
                "-NonInteractive",
                "-Command",
                "Start-Sleep -Seconds 60",
            ])
            .stdin(Stdio::piped())
            .stdout(Stdio::piped())
            .stderr(Stdio::piped());
        let (processo, job) =
            spawn_suspenso_no_job(&mut comando).expect("iniciar filho sintético sem sessão");
        let mut api = montar_api_supervisionada(
            processo,
            job,
            Zeroizing::new(STANDARD.encode([0x5a_u8; 32])),
            Zeroizing::new(STANDARD.encode([0xa5_u8; 32])),
        )
        .expect("montar supervisor sintético");
        api.pronta = true;
        api.estado = EstadoSupervisor::Erro;

        assert!(tauri::async_runtime::block_on(api.consultar_sessao()).is_err());
        assert_eq!(api.estado, EstadoSupervisor::Erro);
        assert!(!api.pode_encaminhar());
        let _ = api.processo.kill();
        let _ = api.processo.wait();
    }

    #[test]
    fn queda_durante_consulta_de_sessao_bloqueia_encaminhamento_e_libera_porta() {
        let _exclusao_porta = lock_porta_api();
        let nonce = STANDARD.encode([0xa5_u8; 32]);
        let marcador = format!("{{\"version\":1,\"type\":\"ready\",\"nonce\":\"{nonce}\"}}");
        let script = format!(
            "$listener = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, 5070); $listener.Start(); [Console]::Out.WriteLine('{}'); $client = $listener.AcceptTcpClient(); Start-Sleep -Milliseconds 300; $client.Close(); $listener.Stop()",
            marcador.replace('\'', "''")
        );
        let mut comando = Command::new("powershell.exe");
        comando
            .args(["-NoProfile", "-NonInteractive", "-Command", &script])
            .stdin(Stdio::piped())
            .stdout(Stdio::piped())
            .stderr(Stdio::piped());
        let (processo, job) = spawn_suspenso_no_job(&mut comando)
            .expect("iniciar servidor HTTP sintético do próprio filho");
        let mut api = montar_api_supervisionada(
            processo,
            job,
            Zeroizing::new(STANDARD.encode([0x5a_u8; 32])),
            Zeroizing::new(nonce),
        )
        .expect("montar supervisor sintético");
        api.aguardar_prontidao_com_prazo(Duration::from_secs(5))
            .expect("aguardar o filho próprio publicar prontidão");
        assert_eq!(api.estado(), EstadoSupervisor::AguardandoBackend);

        assert!(tauri::async_runtime::block_on(api.consultar_sessao()).is_err());
        assert_eq!(api.estado, EstadoSupervisor::Erro);
        assert!(!api.pode_encaminhar());
        assert!(!api.sessao_validada());
        let status = esperar_saida(&mut api.processo, Duration::from_secs(2));
        assert!(
            status.success(),
            "o filho sintético encerra durante a consulta"
        );
        let listener_reabertura = TcpListener::bind((Ipv4Addr::LOCALHOST, 5070))
            .expect("porta liberada após a queda do backend");
        drop(listener_reabertura);
    }

    #[test]
    fn shutdown_gracioso_aguarda_backend_e_forca_job_apos_limite_de_10s() {
        let script = "$linha = [Console]::In.ReadLine(); if ($linha -match 'shutdown' -and $linha -match 'nonce') { exit 0 }; exit 2";
        let mut comando = Command::new("powershell.exe");
        comando
            .args(["-NoProfile", "-NonInteractive", "-Command", script])
            .stdin(Stdio::piped())
            .stdout(Stdio::piped())
            .stderr(Stdio::piped());
        let (processo, job) =
            spawn_suspenso_no_job(&mut comando).expect("iniciar backend sintético no Job Object");
        let mut api = montar_api_supervisionada(
            processo,
            job,
            Zeroizing::new(STANDARD.encode([0x5a_u8; 32])),
            Zeroizing::new(STANDARD.encode([0xa5_u8; 32])),
        )
        .expect("montar supervisor sintético");
        let inicio = Instant::now();
        api.encerrar_graciosamente();
        assert!(
            api.processo
                .try_wait()
                .expect("consultar shutdown")
                .is_some()
        );
        assert!(inicio.elapsed() < Duration::from_secs(10));

        let mut comando_lento = Command::new("powershell.exe");
        comando_lento
            .args([
                "-NoProfile",
                "-NonInteractive",
                "-Command",
                "Start-Sleep -Seconds 60",
            ])
            .stdin(Stdio::piped())
            .stdout(Stdio::piped())
            .stderr(Stdio::piped());
        let (processo, job) =
            spawn_suspenso_no_job(&mut comando_lento).expect("iniciar worker lento no Job Object");
        let mut api_lenta = montar_api_supervisionada(
            processo,
            job,
            Zeroizing::new(STANDARD.encode([0x5a_u8; 32])),
            Zeroizing::new(STANDARD.encode([0xa5_u8; 32])),
        )
        .expect("montar supervisor com worker lento");
        let inicio = Instant::now();
        api_lenta.encerrar_graciosamente();
        let duracao = inicio.elapsed();
        assert!(duracao >= Duration::from_secs(10));
        assert!(duracao < Duration::from_secs(11));
        assert!(
            api_lenta
                .processo
                .try_wait()
                .expect("consultar término forçado")
                .is_some()
        );
    }

    #[test]
    fn listener_alheio_healthy_permanece_intocado_e_nao_recebe_bearer() {
        let _exclusao_porta = lock_porta_api();
        let api_exe = executavel_api_publicado()
            .expect("publish autocontido sintético em desktop/publish/api");
        let listener = TcpListener::bind((Ipv4Addr::LOCALHOST, 5070))
            .expect("reservar porta sintética 5070 para o listener alheio");
        listener
            .set_nonblocking(true)
            .expect("configurar listener sintético");
        let listener_thread = listener.try_clone().expect("clonar listener sintético");
        listener_thread
            .set_nonblocking(true)
            .expect("configurar listener sintético no worker");
        let (parar_tx, parar_rx) = mpsc::channel::<()>();
        let (requisicoes_tx, requisicoes_rx) = mpsc::channel::<String>();
        let servidor = thread::spawn(move || {
            loop {
                if parar_rx.try_recv().is_ok() {
                    break;
                }
                match listener_thread.accept() {
                    Ok((mut stream, _)) => {
                        let _ = stream.set_read_timeout(Some(Duration::from_secs(2)));
                        let mut requisicao = [0_u8; 4096];
                        let tamanho = stream.read(&mut requisicao).unwrap_or_default();
                        let _ = requisicoes_tx
                            .send(String::from_utf8_lossy(&requisicao[..tamanho]).into_owned());
                        let resposta = b"Healthy";
                        let _ = write!(
                            stream,
                            "HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nContent-Length: {}\r\nConnection: close\r\n\r\n",
                            resposta.len()
                        );
                        let _ = stream.write_all(resposta);
                    }
                    Err(erro) if erro.kind() == io::ErrorKind::WouldBlock => {
                        thread::sleep(Duration::from_millis(10));
                    }
                    Err(_) => break,
                }
            }
        });

        let diretorio =
            std::env::temp_dir().join(format!("desktop-untrusted-{}", std::process::id()));
        std::fs::create_dir_all(&diretorio).expect("criar diretório sintético");
        let banco = diretorio.join("vendas.sqlite");
        let mut api =
            iniciar_api_por_executavel(&api_exe, &banco).expect("iniciar somente o filho próprio");

        let prontidao = api.aguardar_prontidao_com_prazo(Duration::from_secs(10));
        let sessao = tauri::async_runtime::block_on(api.consultar_sessao());
        let status = esperar_saida(&mut api.processo, Duration::from_secs(5));

        thread::sleep(Duration::from_millis(100));
        let _ = parar_tx.send(());
        servidor.join().expect("encerrar servidor sintético");
        assert!(
            prontidao.is_err(),
            "listener sem filho próprio não comprova ready"
        );
        assert!(sessao.is_err(), "sessão não deve ser consultada sem ready");
        assert!(
            !status.success(),
            "filho próprio deve falhar sem adotar a porta alheia"
        );
        assert!(
            requisicoes_rx.try_recv().is_err(),
            "o listener que responde Healthy não deve receber nem Bearer nem outra requisição"
        );
        let conexao = TcpStream::connect(listener.local_addr().expect("endereço do listener"));
        assert!(
            conexao.is_ok(),
            "o supervisor não deve encerrar o listener alheio"
        );

        drop(api);
        drop(listener);
        let _ = std::fs::remove_dir_all(diretorio);
    }

    #[test]
    fn inicia_api_com_ambiente_hostil_neutralizado_e_segredo_apenas_no_filho() {
        let _exclusao_porta = lock_porta_api();
        let Some(api) = executavel_api_publicado() else {
            panic!("Publish autocontido sintético ausente em desktop/publish/api.");
        };
        let porta = SocketAddr::new(IpAddr::V4(Ipv4Addr::LOCALHOST), 5070);
        if TcpStream::connect_timeout(&porta, Duration::from_millis(150)).is_ok() {
            panic!(
                "A porta reservada do piloto já está em uso; nenhum processo externo será tocado."
            );
        }

        let diretorio =
            std::env::temp_dir().join(format!("desktop-supervisor-{}", std::process::id()));
        std::fs::create_dir_all(&diretorio).expect("criar diretório sintético");
        let banco = diretorio.join("vendas.sqlite");
        let banco_hostil = diretorio.join("nao-usar.sqlite");
        let segredo = STANDARD.encode([0x5a_u8; 32]);
        let ambiente_hostil = vec![
            (
                OsString::from("SystemRoot"),
                env::var_os("SystemRoot").expect("SystemRoot"),
            ),
            (OsString::from("PATH"), OsString::from("C:\\hostil\\bin")),
            (
                OsString::from("Backend__CaminhoBanco"),
                banco_hostil.clone().into_os_string(),
            ),
            (OsString::from("Backend__Porta"), OsString::from("5099")),
            (
                OsString::from("Backend__ModoAvaliacao"),
                OsString::from("true"),
            ),
            (
                OsString::from("Backend__ModoDesktop"),
                OsString::from("false"),
            ),
            (
                OsString::from("Backend__SegredoLocal"),
                OsString::from("segredo-herdado-hostil"),
            ),
            (
                OsString::from("Kestrel__Endpoints__Hostil__Url"),
                OsString::from("http://0.0.0.0:5088"),
            ),
            (
                OsString::from("ASPNETCORE_URLS"),
                OsString::from("http://0.0.0.0:5089"),
            ),
            (
                OsString::from("DOTNET_ENVIRONMENT"),
                OsString::from("Development"),
            ),
        ];
        let comando = construir_comando(&api, &banco, &segredo, &ambiente_hostil)
            .expect("criar comando isolado");
        assert!(
            comando
                .get_args()
                .all(|argumento| !argumento.to_string_lossy().contains(&segredo))
        );
        let variaveis = comando
            .get_envs()
            .filter_map(|(nome, valor)| {
                valor.map(|valor| {
                    (
                        nome.to_string_lossy().into_owned(),
                        valor.to_string_lossy().into_owned(),
                    )
                })
            })
            .collect::<std::collections::HashMap<_, _>>();
        assert_eq!(
            variaveis.get("Backend__CaminhoBanco"),
            Some(&banco.to_string_lossy().into_owned())
        );
        assert_eq!(
            variaveis.get("Backend__Porta").map(String::as_str),
            Some("5070")
        );
        assert_eq!(
            variaveis.get("Backend__ModoAvaliacao").map(String::as_str),
            Some("false")
        );
        assert_eq!(variaveis.get("Backend__SegredoLocal"), Some(&segredo));
        assert_eq!(
            variaveis.get("DOTNET_ENVIRONMENT").map(String::as_str),
            Some("Production")
        );
        assert!(!variaveis.contains_key("Kestrel__Endpoints__Hostil__Url"));
        assert!(!variaveis.contains_key("ASPNETCORE_URLS"));
        assert!(!variaveis.contains_key("PATH") || !variaveis["PATH"].contains("hostil"));

        let nonce = Zeroizing::new(STANDARD.encode([0xa5_u8; 32]));
        let nonce_esperado = nonce.to_string();
        let mut processo = iniciar_comando(comando, Zeroizing::new(segredo.clone()), nonce)
            .expect("iniciar backend autocontido");
        let mut entrada = processo.entrada.take().expect("stdin privado");
        assert!(!tauri::async_runtime::block_on(processo.consultar_sessao()).is_ok());
        processo
            .aguardar_prontidao_com_prazo(Duration::from_secs(20))
            .expect("aguardar ready vinculado ao filho");
        assert_eq!(processo.nonce(), nonce_esperado);
        let sessao = tauri::async_runtime::block_on(processo.consultar_sessao())
            .expect("validar sessão autenticada após ready");
        assert_eq!(sessao["modo"], "Local");
        assert!(processo.sessao_validada());

        assert!(
            banco.is_file(),
            "o caminho fixo deve ser usado pelo backend"
        );
        assert!(
            !banco_hostil.exists(),
            "o caminho hostil herdado não deve ser usado"
        );
        let corpo = health_loopback(porta);
        assert!(corpo.contains("Healthy"));
        assert!(!corpo.contains(&segredo));
        assert!(!sessao.to_string().contains(&segredo));
        assert_loopback_only(porta.port());
        writeln!(
            entrada,
            "{{\"version\":1,\"type\":\"shutdown\",\"nonce\":\"{}\"}}",
            processo.nonce()
        )
        .expect("shutdown privado válido");
        entrada.flush().expect("flush do shutdown");
        drop(entrada);

        let status = esperar_saida(&mut processo.processo, Duration::from_secs(10));
        assert!(
            status.success(),
            "shutdown sintético deve encerrar sem falha"
        );
        assert!(!processo.pode_encaminhar());
        assert!(!processo.sessao_validada());
        let listener_reabertura = TcpListener::bind((Ipv4Addr::LOCALHOST, 5070))
            .expect("porta liberada após saída do backend sintético");
        drop(listener_reabertura);
        {
            let linhas = processo.linhas_capturadas.lock().expect("captura stdout");
            assert!(linhas.iter().all(|linha| !linha.contains(&segredo)));
        }

        drop(processo);
        let _ = std::fs::remove_dir_all(diretorio);
    }

    #[test]
    fn cliente_ipc_nao_segue_redirect_e_envia_bearer_somente_ao_loopback() {
        let _exclusao_porta = lock_porta_api();
        let listener =
            TcpListener::bind((Ipv4Addr::LOCALHOST, 5070)).expect("reservar loopback sintético");
        listener.set_nonblocking(true).expect("modo não bloqueante");
        let servidor = thread::spawn(move || {
            let limite = Instant::now() + Duration::from_secs(3);
            let mut requisicoes = Vec::new();
            while Instant::now() < limite {
                match listener.accept() {
                    Ok((mut stream, _)) => {
                        stream
                            .set_read_timeout(Some(Duration::from_secs(2)))
                            .unwrap();
                        let mut buffer = [0_u8; 4096];
                        let tamanho = stream.read(&mut buffer).unwrap_or_default();
                        requisicoes.push(String::from_utf8_lossy(&buffer[..tamanho]).into_owned());
                        let corpo = b"redirect response";
                        let resposta = format!(
                            "HTTP/1.1 302 Found\r\nLocation: http://127.0.0.1:5070/fora-da-allowlist\r\nContent-Length: {}\r\nConnection: close\r\n\r\n",
                            corpo.len()
                        );
                        let _ = stream.write_all(resposta.as_bytes());
                        let _ = stream.write_all(corpo);
                        let _ = stream.flush();
                    }
                    Err(erro) if erro.kind() == io::ErrorKind::WouldBlock => {
                        if !requisicoes.is_empty() {
                            thread::sleep(Duration::from_millis(300));
                            break;
                        }
                        thread::sleep(Duration::from_millis(5));
                    }
                    Err(_) => break,
                }
            }
            requisicoes
        });

        let mut api = api_sintetica_pronta();
        let resposta = tauri::async_runtime::block_on(api.encaminhar(PedidoIpc {
            operacao: "consultar_sessao".to_owned(),
            dados: "{}".to_owned(),
        }))
        .expect("retornar resposta HTTP sem seguir redirect");
        assert_eq!(resposta.status, 302);
        assert_eq!(resposta.corpo, "redirect response");
        let requisicoes = servidor.join().expect("encerrar servidor sintético");
        assert_eq!(
            requisicoes.len(),
            1,
            "redirect não pode gerar outra requisição"
        );
        assert!(requisicoes[0].starts_with("GET /api/v1/sessao HTTP/1.1"));
        assert!(
            requisicoes[0]
                .to_ascii_lowercase()
                .contains("authorization: bearer synthetic-secret")
        );
        assert!(!resposta.corpo.contains("synthetic-secret"));
        terminar_api_sintetica(&mut api);
    }

    #[test]
    fn processo_morto_antes_do_envio_nao_faz_io_http() {
        let _exclusao_porta = lock_porta_api();
        let listener = TcpListener::bind((Ipv4Addr::LOCALHOST, 5070))
            .expect("reservar loopback sem aceitar requisições");
        listener.set_nonblocking(true).expect("modo não bloqueante");
        let mut api = api_sintetica_pronta();
        api.processo.kill().expect("simular queda antes do pedido");
        let _ = api.processo.wait();

        let resultado = tauri::async_runtime::block_on(api.encaminhar(PedidoIpc {
            operacao: "consultar_sessao".to_owned(),
            dados: "{}".to_owned(),
        }));
        assert!(resultado.is_err());
        assert!(
            listener.accept().is_err(),
            "processo morto não deve iniciar HTTP"
        );
    }

    #[test]
    fn perda_de_resposta_apos_envio_de_escrita_nao_reenvia_comando() {
        let _exclusao_porta = lock_porta_api();
        let listener = TcpListener::bind((Ipv4Addr::LOCALHOST, 5070))
            .expect("reservar loopback para perda simulada");
        listener.set_nonblocking(true).expect("modo não bloqueante");
        let servidor = thread::spawn(move || {
            let limite = Instant::now() + Duration::from_secs(3);
            let mut quantidade = 0;
            while Instant::now() < limite {
                match listener.accept() {
                    Ok((mut stream, _)) => {
                        quantidade += 1;
                        let mut buffer = [0_u8; 4096];
                        let _ = stream.read(&mut buffer);
                        drop(stream); // Simula resposta perdida depois do encaminhamento.
                    }
                    Err(erro) if erro.kind() == io::ErrorKind::WouldBlock => {
                        if quantidade > 0 {
                            thread::sleep(Duration::from_millis(300));
                            break;
                        }
                        thread::sleep(Duration::from_millis(5));
                    }
                    Err(_) => break,
                }
            }
            quantidade
        });
        let mut api = api_sintetica_pronta();
        let pedido = PedidoIpc {
            operacao: "alterar_status".to_owned(),
            dados: r#"{"vendaId":"v1","novoStatus":"Inativo","referencia":"2027-02-01","revisaoEsperada":"1"}"#.to_owned(),
        };
        let resultado = tauri::async_runtime::block_on(api.encaminhar(pedido));
        assert!(
            resultado.is_err(),
            "perda após encaminhamento é indeterminada"
        );
        assert_eq!(servidor.join().expect("encerrar servidor de perda"), 1);
        terminar_api_sintetica(&mut api);
    }

    #[test]
    fn timeout_de_resposta_nao_gera_retentativa() {
        let _exclusao_porta = lock_porta_api();
        let listener =
            TcpListener::bind((Ipv4Addr::LOCALHOST, 5070)).expect("reservar loopback para timeout");
        listener.set_nonblocking(true).expect("modo não bloqueante");
        let servidor = thread::spawn(move || {
            let limite = Instant::now() + Duration::from_secs(3);
            let mut quantidade = 0;
            while Instant::now() < limite {
                match listener.accept() {
                    Ok((mut stream, _)) => {
                        quantidade += 1;
                        let mut buffer = [0_u8; 4096];
                        let _ = stream.read(&mut buffer);
                        thread::sleep(Duration::from_millis(200));
                        let corpo = b"ok";
                        let resposta = format!(
                            "HTTP/1.1 200 OK\r\nContent-Length: {}\r\nConnection: close\r\n\r\n",
                            corpo.len()
                        );
                        let _ = stream.write_all(resposta.as_bytes());
                        let _ = stream.write_all(corpo);
                    }
                    Err(erro) if erro.kind() == io::ErrorKind::WouldBlock => {
                        if quantidade > 0 {
                            thread::sleep(Duration::from_millis(200));
                            break;
                        }
                        thread::sleep(Duration::from_millis(5));
                    }
                    Err(_) => break,
                }
            }
            quantidade
        });
        let mut api = api_sintetica_pronta();
        let resultado = tauri::async_runtime::block_on(api.encaminhar_com_prazo(
            PedidoIpc {
                operacao: "consultar_sessao".to_owned(),
                dados: "{}".to_owned(),
            },
            Duration::from_millis(60),
        ));
        assert!(resultado.is_err(), "timeout deve retornar falha sem replay");
        assert_eq!(servidor.join().expect("encerrar servidor de timeout"), 1);
        terminar_api_sintetica(&mut api);
    }

    fn api_sintetica_pronta() -> ApiSupervisionada {
        let mut comando = Command::new("powershell.exe");
        comando
            .args([
                "-NoProfile",
                "-NonInteractive",
                "-Command",
                "Start-Sleep -Seconds 60",
            ])
            .stdin(Stdio::piped())
            .stdout(Stdio::piped())
            .stderr(Stdio::piped());
        let (processo, job) =
            spawn_suspenso_no_job(&mut comando).expect("iniciar processo sintético próprio");
        let mut api = montar_api_supervisionada(
            processo,
            job,
            Zeroizing::new("synthetic-secret".to_owned()),
            Zeroizing::new("synthetic-nonce".to_owned()),
        )
        .expect("montar supervisor sintético");
        api.pronta = true;
        api.sessao_validada = true;
        api.estado = EstadoSupervisor::Pronto;
        api
    }

    fn terminar_api_sintetica(api: &mut ApiSupervisionada) {
        let _ = api.job.terminar();
        let _ = api.processo.wait();
        api.estado = EstadoSupervisor::Erro;
    }

    fn executavel_api_publicado() -> Option<PathBuf> {
        let raiz = PathBuf::from(env!("CARGO_MANIFEST_DIR"));
        let caminho = raiz
            .join("..")
            .join("publish")
            .join("api")
            .join(API_EXECUTAVEL);
        caminho
            .canonicalize()
            .ok()
            .filter(|arquivo| arquivo.is_file())
    }

    fn health_loopback(endereco: SocketAddr) -> String {
        let mut conexao = TcpStream::connect_timeout(&endereco, Duration::from_secs(3))
            .expect("API deve aceitar loopback após ready");
        conexao
            .set_read_timeout(Some(Duration::from_secs(3)))
            .expect("timeout local");
        write!(
            conexao,
            "GET /health HTTP/1.1\r\nHost: 127.0.0.1\r\nConnection: close\r\n\r\n"
        )
        .expect("requisição sintética de health");
        let mut resposta = String::new();
        conexao
            .read_to_string(&mut resposta)
            .expect("resposta HTTP local");
        assert!(resposta.starts_with("HTTP/1.1 200"));
        resposta
    }

    fn assert_loopback_only(porta: u16) {
        let script = format!(
            "[System.Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners() | Where-Object {{ $_.Port -eq {porta} }} | ForEach-Object {{ $_.Address.ToString() }}"
        );
        let resultado = Command::new("powershell.exe")
            .args(["-NoProfile", "-NonInteractive", "-Command", &script])
            .output()
            .expect("consultar sockets locais no Windows");
        assert!(resultado.status.success());
        let saida = String::from_utf8_lossy(&resultado.stdout);
        let enderecos = saida
            .lines()
            .map(str::trim)
            .filter(|linha| !linha.is_empty())
            .collect::<Vec<_>>();
        assert!(
            !enderecos.is_empty(),
            "API deve manter listener até o shutdown"
        );
        assert!(enderecos.iter().all(|endereco| *endereco == "127.0.0.1"));
    }

    fn esperar_saida(processo: &mut Child, prazo: Duration) -> ExitStatus {
        let limite = Instant::now() + prazo;
        loop {
            if let Some(status) = processo.try_wait().expect("consultar saída do backend") {
                return status;
            }
            assert!(
                Instant::now() < limite,
                "backend excedeu prazo de shutdown do teste"
            );
            thread::sleep(Duration::from_millis(50));
        }
    }
}
