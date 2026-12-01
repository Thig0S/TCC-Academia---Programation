use crate::job::spawn_suspenso_no_job;
use std::env;
use std::io;
use std::path::{Path, PathBuf};
use std::process::{Command, Stdio};
use std::time::{SystemTime, UNIX_EPOCH};

const EXECUTAVEL_IMPORTADOR: &str = "VendasEmAberto.Importador.exe";
const CAMINHO_RECURSO_IMPORTADOR: [&str; 3] = ["backend", "importador", EXECUTAVEL_IMPORTADOR];

/// Creates and verifies a new backup before the caller opens an existing pilot database.
/// A missing database is a first-use case and requires no backup.
pub fn salvaguardar_banco_existente(
    diretorio_recursos: &Path,
    caminho_banco: &Path,
) -> io::Result<Option<PathBuf>> {
    if !caminho_banco.is_absolute() {
        return Err(erro_backup());
    }

    match std::fs::symlink_metadata(caminho_banco) {
        Err(erro) if erro.kind() == io::ErrorKind::NotFound => return Ok(None),
        Err(_) => return Err(erro_backup()),
        Ok(metadata) if metadata.file_type().is_symlink() || !metadata.is_file() => {
            return Err(erro_backup());
        }
        Ok(_) => {}
    }

    let importador = resolver_executavel_importador(diretorio_recursos)?;
    salvaguardar_com_importador(caminho_banco, &importador)
}

fn salvaguardar_com_importador(
    caminho_banco: &Path,
    importador: &Path,
) -> io::Result<Option<PathBuf>> {
    let diretorio_dados = caminho_banco.parent().ok_or_else(erro_backup)?;
    let diretorio_dados = diretorio_dados.canonicalize().map_err(|_| erro_backup())?;
    let diretorio_backups = diretorio_dados.join("backups");
    match std::fs::create_dir(&diretorio_backups) {
        Ok(()) => {}
        Err(erro) if erro.kind() == io::ErrorKind::AlreadyExists && diretorio_backups.is_dir() => {}
        Err(_) => return Err(erro_backup()),
    }

    let diretorio_backups_real = diretorio_backups
        .canonicalize()
        .map_err(|_| erro_backup())?;
    if diretorio_backups_real != diretorio_backups
        || !diretorio_backups_real.starts_with(&diretorio_dados)
    {
        return Err(erro_backup());
    }

    let destino = novo_destino_backup(&diretorio_backups_real)?;
    if destino.exists() {
        return Err(erro_backup());
    }

    executar_cli_backup(&importador, caminho_banco, &destino)?;

    let metadata = std::fs::symlink_metadata(&destino).map_err(|_| erro_backup())?;
    if metadata.file_type().is_symlink() || !metadata.is_file() || metadata.len() == 0 {
        return Err(erro_backup());
    }
    Ok(Some(destino))
}

fn resolver_executavel_importador(diretorio_recursos: &Path) -> io::Result<PathBuf> {
    if !diretorio_recursos.is_absolute() {
        return Err(erro_backup());
    }
    let raiz = diretorio_recursos
        .canonicalize()
        .map_err(|_| erro_backup())?;
    let candidato = CAMINHO_RECURSO_IMPORTADOR
        .iter()
        .fold(raiz.clone(), |caminho, parte| caminho.join(parte));
    let executavel = candidato.canonicalize().map_err(|_| erro_backup())?;
    if !executavel.is_file() || !executavel.starts_with(raiz) {
        return Err(erro_backup());
    }
    Ok(executavel)
}

fn novo_destino_backup(diretorio: &Path) -> io::Result<PathBuf> {
    let mut aleatorio = [0_u8; 16];
    getrandom::fill(&mut aleatorio).map_err(|_| erro_backup())?;
    let aleatorio_hex = aleatorio
        .iter()
        .map(|byte| format!("{byte:02x}"))
        .collect::<String>();
    let agora = SystemTime::now()
        .duration_since(UNIX_EPOCH)
        .map_err(|_| erro_backup())?
        .as_secs();
    Ok(diretorio.join(format!("vendas-{agora}-{aleatorio_hex}.sqlite")))
}

fn executar_cli_backup(importador: &Path, origem: &Path, destino: &Path) -> io::Result<()> {
    let system_root = env::var_os("SystemRoot").ok_or_else(erro_backup)?;
    let system_root_texto = system_root.to_string_lossy();
    let caminho_sistema = format!("{system_root_texto};{system_root_texto}\\System32");
    let diretorio_executavel = importador.parent().ok_or_else(erro_backup)?;
    let mut comando = Command::new(importador);
    comando
        .current_dir(diretorio_executavel)
        .arg("backup")
        .arg(origem)
        .arg(destino)
        .env_clear()
        .env("SystemRoot", &system_root)
        .env("WINDIR", &system_root)
        .env("PATH", caminho_sistema)
        .env("DOTNET_ENVIRONMENT", "Production")
        .env("ASPNETCORE_ENVIRONMENT", "Production")
        .stdin(Stdio::null())
        .stdout(Stdio::null())
        .stderr(Stdio::null());

    let (mut processo, job) = spawn_suspenso_no_job(&mut comando).map_err(|_| erro_backup())?;
    let status = processo.wait().map_err(|_| erro_backup())?;
    drop(job);
    if !status.success() {
        return Err(erro_backup());
    }
    Ok(())
}

fn erro_backup() -> io::Error {
    io::Error::other("Não foi possível criar e verificar a salvaguarda local do piloto.")
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::fs;
    use std::io::Write;

    fn importador_publicado() -> PathBuf {
        PathBuf::from(env!("CARGO_MANIFEST_DIR"))
            .join("..")
            .join("publish")
            .join("importador")
            .join(EXECUTAVEL_IMPORTADOR)
            .canonicalize()
            .expect("Importador autocontido publicado")
    }

    #[test]
    fn banco_ausente_nao_inicia_importador_nem_cria_backup() {
        let raiz = env::temp_dir().join(format!("desktop-backup-ausente-{}", std::process::id()));
        let _ = fs::remove_dir_all(&raiz);
        fs::create_dir_all(&raiz).expect("criar diretório sintético");
        let banco = raiz.join("vendas.sqlite");

        assert_eq!(
            salvaguardar_banco_existente(Path::new("recursos-inexistentes"), &banco)
                .expect("primeiro uso não exige salvaguarda"),
            None
        );
        assert!(!raiz.join("backups").exists());
        let _ = fs::remove_dir_all(raiz);
    }

    #[test]
    fn importador_de_recurso_exige_executavel_dentro_da_raiz_empacotada() {
        let raiz = env::temp_dir().join(format!("desktop-recursos-backup-{}", std::process::id()));
        let _ = fs::remove_dir_all(&raiz);
        let executavel = raiz
            .join("backend")
            .join("importador")
            .join(EXECUTAVEL_IMPORTADOR);
        fs::create_dir_all(executavel.parent().expect("pasta do importador"))
            .expect("criar recurso sintético");
        fs::write(&executavel, b"synthetic executable placeholder")
            .expect("criar marcador sintético");

        assert_eq!(
            resolver_executavel_importador(&raiz).expect("resolver importador empacotado"),
            executavel
                .canonicalize()
                .expect("normalizar executável sintético")
        );
        assert!(resolver_executavel_importador(Path::new("recursos-relativos")).is_err());
        let _ = fs::remove_dir_all(raiz);
    }

    #[test]
    fn banco_existente_recebe_backup_novo_verificado_pela_cli_empacotada() {
        let raiz = env::temp_dir().join(format!("desktop-backup-existente-{}", std::process::id()));
        let _ = fs::remove_dir_all(&raiz);
        fs::create_dir_all(&raiz).expect("criar diretório sintético");
        let banco = raiz.join("vendas.sqlite");
        criar_banco_sintetico(&banco);

        let backup = salvaguardar_com_importador(&banco, &importador_publicado())
            .expect("criar e verificar backup")
            .expect("banco existente precisa de backup");

        let diretorio_backups = raiz
            .join("backups")
            .canonicalize()
            .expect("diretório de backup canônico");
        assert_eq!(backup.parent(), Some(diretorio_backups.as_path()));
        assert!(backup.is_file());
        assert_ne!(backup, banco);
        let _ = fs::remove_dir_all(raiz);
    }

    #[test]
    fn falha_de_backup_nao_altera_origem_e_nao_apaga_artefatos() {
        let raiz = env::temp_dir().join(format!("desktop-backup-corrupto-{}", std::process::id()));
        let _ = fs::remove_dir_all(&raiz);
        fs::create_dir_all(&raiz).expect("criar diretório sintético");
        let banco = raiz.join("vendas.sqlite");
        fs::write(&banco, b"synthetic corrupt sqlite").expect("criar origem corrompida");
        let bytes_origem = fs::read(&banco).expect("ler origem sintética");

        assert!(salvaguardar_com_importador(&banco, &importador_publicado()).is_err());
        assert_eq!(fs::read(&banco).expect("origem preservada"), bytes_origem);
        assert!(raiz.join("backups").is_dir());
        let _ = fs::remove_dir_all(raiz);
    }

    #[test]
    fn destino_backups_indisponivel_falha_sem_alterar_banco() {
        let raiz = env::temp_dir().join(format!("desktop-backup-destino-{}", std::process::id()));
        let _ = fs::remove_dir_all(&raiz);
        fs::create_dir_all(&raiz).expect("criar diretório sintético");
        let banco = raiz.join("vendas.sqlite");
        criar_banco_sintetico(&banco);
        let origem = fs::read(&banco).expect("capturar origem sintética");
        fs::write(raiz.join("backups"), b"ocupado").expect("ocupar destino de backups");

        assert!(salvaguardar_com_importador(&banco, &importador_publicado()).is_err());
        assert_eq!(fs::read(&banco).expect("origem preservada"), origem);
        assert_eq!(
            fs::read(raiz.join("backups")).expect("ocupante preservado"),
            b"ocupado"
        );
        let _ = fs::remove_dir_all(raiz);
    }

    fn criar_banco_sintetico(caminho: &Path) {
        let _exclusao_porta = crate::supervisor::lock_porta_api();
        let raiz = PathBuf::from(env!("CARGO_MANIFEST_DIR"))
            .join("..")
            .canonicalize()
            .expect("raiz desktop");
        let executavel_api = raiz
            .join("publish")
            .join("api")
            .join("VendasEmAberto.Api.exe");
        let mut api = crate::supervisor::iniciar_api_por_executavel(&executavel_api, caminho)
            .expect("iniciar API apenas sobre banco sintético temporário");
        api.aguardar_prontidao()
            .expect("preparar schema sintético completo");
        let nonce = api.nonce().to_owned();
        let mut entrada = api.entrada().expect("canal privado sintético");
        writeln!(
            entrada,
            "{{\"version\":1,\"type\":\"shutdown\",\"nonce\":\"{nonce}\"}}"
        )
        .expect("solicitar encerramento do host sintético");
        entrada.flush().expect("enviar encerramento sintético");
        drop(entrada);
        let status = api.processo.wait().expect("aguardar host sintético");
        assert!(
            status.success(),
            "a preparação do banco sintético deve concluir"
        );
    }
}
