#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

pub mod backup;
pub mod dados;
pub mod ipc;
pub mod job;
pub mod maintenance_lock;
pub mod supervisor;

use std::sync::{
    Arc,
    atomic::{AtomicBool, Ordering},
};
use tauri::{Manager, State, WebviewUrl, webview::WebviewWindowBuilder};

fn focar_janela_principal(app: &tauri::AppHandle) -> bool {
    if let Some(janela) = app.get_webview_window("main") {
        let _ = janela.unminimize();
        let _ = janela.show();
        let _ = janela.set_focus();
        true
    } else {
        false
    }
}

fn navegacao_local_permitida(url: &reqwest::Url) -> bool {
    if !url.username().is_empty() || url.password().is_some() {
        return false;
    }

    let aplicativo_local = if cfg!(windows) {
        url.scheme() == "http" && url.host_str() == Some("tauri.localhost") && url.port().is_none()
    } else {
        url.scheme() == "tauri" && url.host_str() == Some("localhost") && url.port().is_none()
    };
    let servidor_dev = cfg!(debug_assertions)
        && url.scheme() == "http"
        && url.host_str() == Some("127.0.0.1")
        && url.port() == Some(4200);

    aplicativo_local || servidor_dev
}

#[tauri::command]
async fn encaminhar_operacao(
    operacao: String,
    dados: String,
    api: State<'_, tauri::async_runtime::Mutex<supervisor::ApiSupervisionada>>,
) -> Result<serde_json::Value, String> {
    let mut api = api.lock().await;
    let resposta = api
        .encaminhar(crate::ipc::PedidoIpc { operacao, dados })
        .await
        .map_err(|_| "Operação local recusada ou sem resposta definitiva.".to_owned())?;
    Ok(serde_json::json!({
        "status": resposta.status,
        "corpo": resposta.corpo,
    }))
}

fn main() {
    let _maintenance_lock = maintenance_lock::MaintenanceLock::adquirir()
        .expect("não foi possível obter o mutex exclusivo do piloto desktop");
    let foco_pendente = Arc::new(AtomicBool::new(false));
    let foco_plugin = Arc::clone(&foco_pendente);
    tauri::Builder::default()
        .plugin(tauri_plugin_single_instance::init(
            move |app, _args, _cwd| {
                if !focar_janela_principal(app) {
                    foco_plugin.store(true, Ordering::Release);
                }
            },
        ))
        .invoke_handler(tauri::generate_handler![encaminhar_operacao])
        .setup(move |app| {
            WebviewWindowBuilder::new(app, "main", WebviewUrl::App("index.html".into()))
                .title("Vendas em Aberto — Piloto Desktop")
                .inner_size(1280.0, 800.0)
                .min_inner_size(390.0, 600.0)
                .on_navigation(navegacao_local_permitida)
                .build()?;
            if foco_pendente.swap(false, Ordering::AcqRel) {
                let _ = focar_janela_principal(app.handle());
            }

            let recursos = app
                .path()
                .resource_dir()
                .map_err(|_| std::io::Error::other("Recursos do piloto indisponíveis."))?;
            let mut api = supervisor::iniciar_api(&recursos)?;
            api.aguardar_prontidao()?;
            tauri::async_runtime::block_on(api.consultar_sessao())?;
            app.manage(tauri::async_runtime::Mutex::new(api));
            Ok(())
        })
        .run(tauri::generate_context!())
        .expect("falha ao iniciar o aplicativo desktop");
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn navegacao_permite_somente_origem_empacotada_e_dev_loopback_exato() {
        let local = if cfg!(windows) {
            "http://tauri.localhost/vendas"
        } else {
            "tauri://localhost/vendas"
        };
        assert!(navegacao_local_permitida(
            &reqwest::Url::parse(local).unwrap()
        ));
        assert!(!navegacao_local_permitida(
            &reqwest::Url::parse("https://example.com/").unwrap()
        ));
        assert!(!navegacao_local_permitida(
            &reqwest::Url::parse("http://tauri.localhost.evil.test/").unwrap()
        ));
        assert!(!navegacao_local_permitida(
            &reqwest::Url::parse("http://user@tauri.localhost/").unwrap()
        ));
        assert!(!navegacao_local_permitida(
            &reqwest::Url::parse("http://127.0.0.1:4201/").unwrap()
        ));
        if cfg!(debug_assertions) {
            assert!(navegacao_local_permitida(
                &reqwest::Url::parse("http://127.0.0.1:4200/").unwrap()
            ));
        } else {
            assert!(!navegacao_local_permitida(
                &reqwest::Url::parse("http://127.0.0.1:4200/").unwrap()
            ));
        }
    }

    #[test]
    fn capability_restringe_comando_a_janela_principal_local_sem_permissoes_genericas() {
        let capability: serde_json::Value =
            serde_json::from_str(include_str!("../capabilities/main-window.json"))
                .expect("capability JSON válido");
        assert_eq!(capability["windows"], serde_json::json!(["main"]));
        assert_eq!(capability["local"], true);
        assert!(capability.get("remote").is_none());
        assert_eq!(
            capability["permissions"],
            serde_json::json!(["allow-encaminhar-operacao", "core:window:allow-destroy"])
        );
        for permission in [
            "shell:default",
            "http:default",
            "fs:default",
            "dialog:default",
        ] {
            assert!(
                !capability["permissions"]
                    .as_array()
                    .unwrap()
                    .iter()
                    .any(|value| value == permission)
            );
        }
    }

    #[test]
    fn csp_permite_assets_locais_estilos_angular_e_ipc_sem_scripts_unsafe() {
        let configuracao: serde_json::Value =
            serde_json::from_str(include_str!("../tauri.conf.json"))
                .expect("configuração Tauri JSON válida");
        let csp = configuracao["app"]["security"]["csp"]
            .as_str()
            .expect("CSP configurada");
        assert!(csp.contains("default-src 'self'"));
        assert!(csp.contains("img-src 'self' asset: http://asset.localhost data:"));
        assert!(csp.contains("style-src 'self' 'unsafe-inline'"));
        assert!(csp.contains("script-src 'self'"));
        assert!(!csp.contains("unsafe-eval"));
        assert!(csp.contains("connect-src ipc: http://ipc.localhost"));
        assert_eq!(
            configuracao["build"]["frontendDist"],
            "../../frontend/dist/vendas-em-aberto-desktop/browser"
        );

        let manifest = include_str!("../Cargo.toml");
        for plugin in [
            "tauri-plugin-shell",
            "tauri-plugin-http",
            "tauri-plugin-fs",
            "tauri-plugin-dialog",
        ] {
            assert!(
                !manifest.contains(plugin),
                "plugin genérico não permitido: {plugin}"
            );
        }
    }

    #[test]
    fn instalador_nsis_bloqueia_manutencao_sem_apagar_dados() {
        let configuracao: serde_json::Value =
            serde_json::from_str(include_str!("../tauri.conf.json"))
                .expect("configuração Tauri JSON válida");
        assert_eq!(
            configuracao["bundle"]["windows"]["nsis"]["installerHooks"],
            "./windows/hooks.nsh"
        );

        let hooks = include_str!("../windows/hooks.nsh");
        assert!(hooks.contains("NSIS_HOOK_PREINSTALL"));
        assert!(hooks.contains("NSIS_HOOK_PREUNINSTALL"));
        assert!(hooks.contains("OpenMutexW"));
        assert!(hooks.contains("MUI_CUSTOMFUNCTION_GUIINIT"));
        assert!(hooks.contains("RestartManager_RegisterFile"));
        assert!(hooks.contains("RSTRTMGR::RmGetList"));
        assert!(hooks.contains("erro Win32 $1 ao consultar o mutex"));
        assert!(hooks.contains("código $5"));
        assert!(hooks.contains("p .r0 ?e"));
        assert!(hooks.contains("Abort"));
        assert!(!hooks.to_lowercase().contains("terminateprocess"));
        assert!(!hooks.contains("RestartManager_Shutdown"));
        assert!(!hooks.contains("RemoveDirectory"));
    }
}
