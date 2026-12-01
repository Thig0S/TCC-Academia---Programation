fn main() {
    tauri_build::try_build(
        tauri_build::Attributes::new()
            .app_manifest(tauri_build::AppManifest::new().commands(&["encaminhar_operacao"])),
    )
    .expect("falha ao gerar permissões do aplicativo desktop");
}
