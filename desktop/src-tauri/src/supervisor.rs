use base64::{Engine as _, engine::general_purpose::STANDARD};
use std::env;
use std::ffi::{OsStr, OsString};
use std::io::{self, Write};
use std::path::{Path, PathBuf};
use std::process::{Child, ChildStderr, ChildStdin, ChildStdout, Command, Stdio};
use zeroize::Zeroizing;

const API_EXECUTAVEL: &str = "VendasEmAberto.Api.exe";
const CAMINHO_RECURSO_API: [&str; 3] = ["backend", "api", API_EXECUTAVEL];
const PORTA_API: &str = "5070";

pub struct ApiSupervisionada {
    pub(crate) processo: Child,
    pub(crate) entrada: Option<ChildStdin>,
    pub(crate) saida: Option<ChildStdout>,
    pub(crate) diagnosticos: Option<ChildStderr>,
    nonce: Zeroizing<String>,
}

impl ApiSupervisionada {
    pub fn id_processo(&self) -> u32 {
        self.processo.id()
    }

    pub fn entrada(&mut self) -> Option<ChildStdin> {
        self.entrada.take()
    }

    pub fn saida(&mut self) -> Option<ChildStdout> {
        self.saida.take()
    }

    pub fn diagnosticos(&mut self) -> Option<ChildStderr> {
        self.diagnosticos.take()
    }

    pub fn nonce(&self) -> &str {
        self.nonce.as_str()
    }
}

impl Drop for ApiSupervisionada {
    fn drop(&mut self) {
        if !matches!(self.processo.try_wait(), Ok(Some(_))) {
            terminar_processo(&mut self.processo);
        }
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

pub fn iniciar_api(
    diretorio_recursos: &Path,
    caminho_banco: &Path,
) -> io::Result<ApiSupervisionada> {
    let executavel = resolver_executavel_api(diretorio_recursos)?;
    iniciar_api_por_executavel(&executavel, caminho_banco)
}

fn iniciar_api_por_executavel(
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
    iniciar_comando(comando, nonce)
}

fn iniciar_comando(
    mut comando: Command,
    nonce: Zeroizing<String>,
) -> io::Result<ApiSupervisionada> {
    let mut processo = comando.spawn().map_err(|_| erro_spawn())?;
    drop(comando);

    let Some(mut entrada) = processo.stdin.take() else {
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

    let inicio = format!(
        "{{\"version\":1,\"type\":\"start\",\"nonce\":\"{}\"}}\n",
        nonce.as_str()
    );
    if entrada.write_all(inicio.as_bytes()).is_err() || entrada.flush().is_err() {
        terminar_processo(&mut processo);
        return Err(erro_canal());
    }

    Ok(ApiSupervisionada {
        processo,
        entrada: Some(entrada),
        saida: Some(saida),
        diagnosticos: Some(diagnosticos),
        nonce,
    })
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

#[cfg(test)]
mod tests {
    use super::*;
    use std::io::{BufRead, BufReader, Read};
    use std::net::{IpAddr, Ipv4Addr, SocketAddr, TcpStream};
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
    fn inicia_api_com_ambiente_hostil_neutralizado_e_segredo_apenas_no_filho() {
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
        let mut processo = iniciar_comando(comando, nonce).expect("iniciar backend autocontido");
        let mut entrada = processo.entrada.take().expect("stdin privado");
        let saida = processo.saida.take().expect("stdout privado");
        let diagnosticos = processo.diagnosticos.take().expect("stderr privado");
        let (tx_saida, rx_saida) = mpsc::channel();
        let (tx_diagnosticos, rx_diagnosticos) = mpsc::channel();
        thread::spawn(move || {
            for linha in BufReader::new(saida).lines() {
                if tx_saida.send(linha.unwrap_or_default()).is_err() {
                    break;
                }
            }
        });
        thread::spawn(move || {
            let mut texto = String::new();
            let _ = BufReader::new(diagnosticos).read_to_string(&mut texto);
            let _ = tx_diagnosticos.send(texto);
        });

        let prazo = Instant::now() + Duration::from_secs(20);
        let mut linhas = Vec::new();
        let mut pronto = false;
        while Instant::now() < prazo {
            match rx_saida.recv_timeout(Duration::from_millis(250)) {
                Ok(linha) => {
                    if linha.contains(&segredo) {
                        terminar_processo(&mut processo.processo);
                        panic!("A credencial apareceu em stdout.");
                    }
                    if let Ok(mensagem) = serde_json::from_str::<serde_json::Value>(&linha)
                        && mensagem["type"] == "ready"
                    {
                        assert_eq!(mensagem["version"], 1);
                        assert_eq!(mensagem["nonce"], processo.nonce());
                        pronto = true;
                        linhas.push(linha);
                        break;
                    }
                    linhas.push(linha);
                }
                Err(mpsc::RecvTimeoutError::Disconnected) => break,
                Err(mpsc::RecvTimeoutError::Timeout) => {}
            }
            if processo
                .processo
                .try_wait()
                .expect("consultar processo")
                .is_some()
            {
                break;
            }
        }
        if !pronto {
            terminar_processo(&mut processo.processo);
            let stderr = rx_diagnosticos
                .recv_timeout(Duration::from_secs(2))
                .unwrap_or_default();
            let status = processo.processo.try_wait().ok().flatten();
            panic!(
                "API não publicou prontidão; status: {status:?}; stdout sintético: {}; stderr sintético: {stderr}",
                linhas.join("\\n")
            );
        }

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
        let linhas_restantes = rx_saida.iter().collect::<Vec<_>>();
        let stderr = rx_diagnosticos
            .recv_timeout(Duration::from_secs(2))
            .unwrap_or_default();
        assert!(
            !stderr.contains(&segredo),
            "a credencial não deve aparecer em stderr"
        );
        assert!(linhas.iter().all(|linha| !linha.contains(&segredo)));
        assert!(
            linhas_restantes
                .iter()
                .all(|linha| !linha.contains(&segredo))
        );

        drop(processo);
        let _ = std::fs::remove_dir_all(diretorio);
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
