#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

pub mod supervisor;

fn main() {
    tauri::Builder::default()
        .run(tauri::generate_context!())
        .expect("falha ao iniciar o aplicativo desktop");
}
