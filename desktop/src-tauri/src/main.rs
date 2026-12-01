#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

pub mod backup;
pub mod dados;
pub mod ipc;
pub mod job;
pub mod supervisor;

use std::sync::Mutex;
use tauri::Manager;

fn focar_janela_principal(app: &tauri::AppHandle) {
    if let Some(janela) = app.get_webview_window("main") {
        let _ = janela.unminimize();
        let _ = janela.show();
        let _ = janela.set_focus();
    }
}

fn main() {
    tauri::Builder::default()
        .plugin(tauri_plugin_single_instance::init(|app, _args, _cwd| {
            focar_janela_principal(app);
        }))
        .setup(|app| {
            let recursos = app
                .path()
                .resource_dir()
                .map_err(|_| std::io::Error::other("Recursos do piloto indisponíveis."))?;
            let mut api = supervisor::iniciar_api(&recursos)?;
            api.aguardar_prontidao()?;
            tauri::async_runtime::block_on(api.consultar_sessao())?;
            app.manage(Mutex::new(api));
            Ok(())
        })
        .run(tauri::generate_context!())
        .expect("falha ao iniciar o aplicativo desktop");
}
