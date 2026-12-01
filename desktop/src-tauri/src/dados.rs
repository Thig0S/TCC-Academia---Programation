use std::env;
use std::io;
use std::path::{Path, PathBuf};

const DIRETORIO_PILOTO: &str = "VendasEmAberto-PilotoDesktop";
const ARQUIVO_BANCO: &str = "vendas.sqlite";

/// Resolve the only supported database destination and creates only its private directory.
/// Database creation/preparation remains the backend's responsibility.
pub fn resolver_caminho_banco_piloto() -> io::Result<PathBuf> {
    let local_app_data = env::var_os("LOCALAPPDATA").ok_or_else(erro_destino)?;
    resolver_criar_caminho_banco(Path::new(&local_app_data))
}

fn resolver_criar_caminho_banco(local_app_data: &Path) -> io::Result<PathBuf> {
    if !local_app_data.is_absolute() || !local_app_data.is_dir() {
        return Err(erro_destino());
    }

    let raiz = local_app_data.canonicalize().map_err(|_| erro_destino())?;
    let diretorio = raiz.join(DIRETORIO_PILOTO);
    match std::fs::create_dir(&diretorio) {
        Ok(()) => {}
        Err(erro) if erro.kind() == io::ErrorKind::AlreadyExists && diretorio.is_dir() => {}
        Err(_) => return Err(erro_destino()),
    }

    let diretorio_real = diretorio.canonicalize().map_err(|_| erro_destino())?;
    if !diretorio_real.starts_with(&raiz) || diretorio_real != diretorio {
        return Err(erro_destino());
    }

    let banco = diretorio_real.join(ARQUIVO_BANCO);
    match std::fs::symlink_metadata(&banco) {
        Ok(metadata) if metadata.file_type().is_symlink() || !metadata.is_file() => {
            return Err(erro_destino());
        }
        Ok(_) => {}
        Err(erro) if erro.kind() == io::ErrorKind::NotFound => {}
        Err(_) => return Err(erro_destino()),
    }

    Ok(banco)
}

fn erro_destino() -> io::Error {
    io::Error::other("Não foi possível resolver o destino privado de dados do piloto.")
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn cria_somente_diretorio_fixo_e_nao_cria_banco_antes_da_api() {
        let raiz = env::temp_dir().join(format!("desktop-dados-{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&raiz);
        std::fs::create_dir_all(&raiz).expect("criar LocalAppData sintético");

        let caminho = resolver_criar_caminho_banco(&raiz).expect("resolver destino fixo");
        let esperado = raiz
            .canonicalize()
            .expect("normalizar raiz sintética")
            .join(DIRETORIO_PILOTO)
            .join(ARQUIVO_BANCO);

        assert_eq!(caminho, esperado);
        assert!(caminho.parent().expect("diretório exclusivo").is_dir());
        assert!(
            !caminho.exists(),
            "a resolução não deve criar nem semear o SQLite"
        );
        assert_eq!(
            std::fs::read_dir(&raiz)
                .expect("listar LocalAppData sintético")
                .count(),
            1,
            "nenhum diretório ou arquivo externo deve ser criado"
        );

        let caminho_reiniciado =
            resolver_criar_caminho_banco(&raiz).expect("resolver o mesmo destino na reabertura");
        assert_eq!(caminho, caminho_reiniciado);
        let _ = std::fs::remove_dir_all(raiz);
    }

    #[test]
    fn recusa_raiz_relativa_ou_ausente_sem_criar_destino_alternativo() {
        assert!(resolver_criar_caminho_banco(Path::new("LocalAppData")).is_err());

        let ausente = env::temp_dir().join(format!("desktop-dados-ausente-{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&ausente);
        assert!(resolver_criar_caminho_banco(&ausente).is_err());
        assert!(!ausente.join(DIRETORIO_PILOTO).exists());
    }

    #[test]
    fn recusa_destino_de_banco_que_seja_diretorio() {
        let raiz = env::temp_dir().join(format!("desktop-dados-conflito-{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&raiz);
        let pasta_banco = raiz.join(DIRETORIO_PILOTO).join(ARQUIVO_BANCO);
        std::fs::create_dir_all(&pasta_banco).expect("criar conflito sintético");

        assert!(resolver_criar_caminho_banco(&raiz).is_err());
        let _ = std::fs::remove_dir_all(raiz);
    }
}
