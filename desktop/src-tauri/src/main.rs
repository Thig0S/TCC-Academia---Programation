#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

pub mod dados;
pub mod job;
pub mod supervisor;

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
        .run(tauri::generate_context!())
        .expect("falha ao iniciar o aplicativo desktop");
}
