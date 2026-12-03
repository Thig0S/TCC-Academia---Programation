#[cfg(windows)]
mod windows_job {
    use std::io;
    use std::os::windows::io::{AsRawHandle, FromRawHandle, OwnedHandle};
    use std::process::{Child, Command};

    use windows::Win32::Foundation::HANDLE;
    #[cfg(test)]
    use windows::Win32::Foundation::{GetHandleInformation, HANDLE_FLAG_INHERIT};
    use windows::Win32::System::Diagnostics::ToolHelp::{
        CreateToolhelp32Snapshot, TH32CS_SNAPTHREAD, THREADENTRY32, Thread32First, Thread32Next,
    };
    use windows::Win32::System::JobObjects::{
        AssignProcessToJobObject, CreateJobObjectW, JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE,
        JOBOBJECT_EXTENDED_LIMIT_INFORMATION, JobObjectExtendedLimitInformation,
        SetInformationJobObject, TerminateJobObject,
    };
    use windows::Win32::System::Threading::{
        CREATE_NO_WINDOW, CREATE_SUSPENDED, OpenThread, ResumeThread, THREAD_SUSPEND_RESUME,
    };

    pub struct JobObject(OwnedHandle);

    impl JobObject {
        pub fn criar() -> io::Result<Self> {
            let handle = unsafe { CreateJobObjectW(None, windows::core::PCWSTR::null()) }
                .map_err(|_| erro_job())?;
            let objeto =
                Self(unsafe { OwnedHandle::from_raw_handle(handle.0 as *mut std::ffi::c_void) });
            let mut limites = JOBOBJECT_EXTENDED_LIMIT_INFORMATION::default();
            limites.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
            unsafe {
                SetInformationJobObject(
                    objeto.handle(),
                    JobObjectExtendedLimitInformation,
                    (&limites as *const JOBOBJECT_EXTENDED_LIMIT_INFORMATION).cast(),
                    std::mem::size_of::<JOBOBJECT_EXTENDED_LIMIT_INFORMATION>() as u32,
                )
            }
            .map_err(|_| erro_job())?;
            Ok(objeto)
        }

        fn handle(&self) -> HANDLE {
            HANDLE(self.0.as_raw_handle() as *mut std::ffi::c_void)
        }

        pub fn associar(&self, processo: &Child) -> io::Result<()> {
            associar_handle(self.handle(), processo)
        }

        pub fn terminar(&self) -> io::Result<()> {
            unsafe { TerminateJobObject(self.handle(), 1) }.map_err(|_| erro_job())
        }

        #[cfg(test)]
        pub fn handle_e_nao_herdavel(&self) -> bool {
            let mut flags = 0;
            unsafe { GetHandleInformation(self.handle(), &mut flags) }.is_ok()
                && flags & HANDLE_FLAG_INHERIT.0 == 0
        }
    }

    pub fn spawn_suspenso_no_job(comando: &mut Command) -> io::Result<(Child, JobObject)> {
        let job = JobObject::criar()?;
        use std::os::windows::process::CommandExt;
        comando.creation_flags(CREATE_SUSPENDED.0 | CREATE_NO_WINDOW.0);
        let mut filho = comando.spawn().map_err(|_| erro_job())?;

        if job.associar(&filho).is_err() {
            let _ = filho.kill();
            let _ = filho.wait();
            return Err(erro_job());
        }

        let thread_id = thread_principal(filho.id()).ok_or_else(|| {
            let _ = job.terminar();
            erro_job()
        });
        let thread_id = match thread_id {
            Ok(id) => id,
            Err(erro) => {
                let _ = filho.wait();
                return Err(erro);
            }
        };
        let thread = unsafe { OpenThread(THREAD_SUSPEND_RESUME, false, thread_id) }.map_err(|_| {
            let _ = job.terminar();
            erro_job()
        });
        let thread = match thread {
            Ok(handle) => handle,
            Err(erro) => {
                let _ = filho.wait();
                return Err(erro);
            }
        };
        let thread = unsafe { OwnedHandle::from_raw_handle(thread.0 as *mut std::ffi::c_void) };
        if unsafe { ResumeThread(HANDLE(thread.as_raw_handle() as *mut std::ffi::c_void)) }
            == u32::MAX
        {
            let _ = job.terminar();
            let _ = filho.wait();
            return Err(erro_job());
        }

        Ok((filho, job))
    }

    fn thread_principal(pid: u32) -> Option<u32> {
        let snapshot = unsafe { CreateToolhelp32Snapshot(TH32CS_SNAPTHREAD, 0) }.ok()?;
        let snapshot = unsafe { OwnedHandle::from_raw_handle(snapshot.0 as *mut std::ffi::c_void) };
        let mut entrada = THREADENTRY32 {
            dwSize: std::mem::size_of::<THREADENTRY32>() as u32,
            ..Default::default()
        };
        let mut encontrado = None;
        if unsafe {
            Thread32First(
                HANDLE(snapshot.as_raw_handle() as *mut std::ffi::c_void),
                &mut entrada,
            )
        }
        .is_ok()
        {
            loop {
                if entrada.th32OwnerProcessID == pid {
                    encontrado = Some(entrada.th32ThreadID);
                    break;
                }
                if unsafe {
                    Thread32Next(
                        HANDLE(snapshot.as_raw_handle() as *mut std::ffi::c_void),
                        &mut entrada,
                    )
                }
                .is_err()
                {
                    break;
                }
            }
        }
        encontrado
    }

    pub(super) fn associar_handle(job: HANDLE, processo: &Child) -> io::Result<()> {
        unsafe {
            AssignProcessToJobObject(
                job,
                HANDLE(processo.as_raw_handle() as *mut std::ffi::c_void),
            )
        }
        .map_err(|_| erro_job())
    }

    fn erro_job() -> io::Error {
        io::Error::other("Não foi possível associar o backend ao Job Object privado.")
    }

    pub use JobObject as PublicJobObject;
    pub use spawn_suspenso_no_job as public_spawn_suspenso_no_job;
}

#[cfg(windows)]
pub use windows_job::{
    PublicJobObject as JobObject, public_spawn_suspenso_no_job as spawn_suspenso_no_job,
};

#[cfg(not(windows))]
pub struct JobObject;

#[cfg(not(windows))]
pub fn spawn_suspenso_no_job(
    comando: &mut std::process::Command,
) -> std::io::Result<(std::process::Child, JobObject)> {
    let filho = comando.spawn()?;
    Ok((filho, JobObject))
}

#[cfg(all(test, windows))]
mod tests {
    use super::windows_job::{JobObject, associar_handle, spawn_suspenso_no_job};
    use std::fs;
    use std::os::windows::io::{AsRawHandle, FromRawHandle, OwnedHandle};
    use std::os::windows::process::CommandExt;
    use std::process::{Command, Stdio};
    use std::thread;
    use std::time::{Duration, Instant};
    use windows::Win32::Foundation::{HANDLE, WAIT_OBJECT_0};
    use windows::Win32::System::Threading::{
        CREATE_SUSPENDED, OpenProcess, PROCESS_SYNCHRONIZE, WaitForSingleObject,
    };

    struct FixturePai(std::process::Child);

    impl FixturePai {
        fn terminar_abruptamente(&mut self) {
            let _ = self.0.kill();
            let _ = self.0.wait();
        }
    }

    impl Drop for FixturePai {
        fn drop(&mut self) {
            self.terminar_abruptamente();
        }
    }

    #[test]
    #[ignore = "fixture iniciado somente pelos testes de morte abrupta do pai"]
    fn fixture_pai_abrupto() {
        let Some(modo) = std::env::var_os("DESKTOP_JOB_FIXTURE_MODE") else {
            return;
        };
        let marcador = std::env::var_os("DESKTOP_JOB_FIXTURE_MARKER").expect("caminho marcador");
        if modo == "before" {
            fs::write(&marcador, "pai pronto antes do spawn").expect("registrar fixture");
            loop {
                thread::sleep(Duration::from_secs(1));
            }
        }

        let mut comando = Command::new("powershell.exe");
        comando
            .args([
                "-NoProfile",
                "-NonInteractive",
                "-Command",
                "Start-Sleep -Seconds 60",
            ])
            .stdin(Stdio::null())
            .stdout(Stdio::null())
            .stderr(Stdio::null());
        let (filho, _job) = spawn_suspenso_no_job(&mut comando).expect("iniciar worker no Job");
        fs::write(&marcador, filho.id().to_string()).expect("registrar PID do worker");
        loop {
            thread::sleep(Duration::from_secs(1));
        }
    }

    #[test]
    fn encerramento_abrupto_do_pai_antes_do_spawn_nao_deixa_worker() {
        let temporario =
            std::env::temp_dir().join(format!("desktop-job-before-{}", std::process::id()));
        let _ = fs::remove_file(&temporario);
        let mut pai = iniciar_fixture_pai("before", &temporario);
        aguardar_marcador(&temporario);
        pai.terminar_abruptamente();
        assert!(
            !fs::read_to_string(&temporario)
                .unwrap_or_default()
                .contains("worker")
        );
        let _ = fs::remove_file(temporario);
    }

    #[test]
    fn processo_supervisionado_inicia_sem_console_visivel() {
        let verificacao = concat!(
            "Add-Type -Name Native -Namespace ConsoleProbe -MemberDefinition ",
            "'[System.Runtime.InteropServices.DllImport(\"kernel32.dll\")] ",
            "public static extern System.IntPtr GetConsoleWindow();'; ",
            "if ([ConsoleProbe.Native]::GetConsoleWindow() -eq [System.IntPtr]::Zero) ",
            "{ 'NO_CONSOLE' } else { 'HAS_CONSOLE' }"
        );
        let mut comando = Command::new("powershell.exe");
        comando
            .args(["-NoProfile", "-NonInteractive", "-Command", verificacao])
            .stdin(Stdio::null())
            .stdout(Stdio::piped())
            .stderr(Stdio::piped());

        let (filho, job) = spawn_suspenso_no_job(&mut comando)
            .expect("iniciar PowerShell de verificação no Job Object");
        let resultado = filho
            .wait_with_output()
            .expect("aguardar processo filho supervisionado");
        drop(job);

        assert!(resultado.status.success());
        assert!(
            String::from_utf8_lossy(&resultado.stdout).contains("NO_CONSOLE"),
            "o filho deve continuar funcional sem abrir console: {}",
            String::from_utf8_lossy(&resultado.stderr)
        );
    }

    #[test]
    fn encerramento_abrupto_do_pai_apos_spawn_termina_worker_do_job() {
        let temporario =
            std::env::temp_dir().join(format!("desktop-job-after-{}", std::process::id()));
        let _ = fs::remove_file(&temporario);
        let mut pai = iniciar_fixture_pai("after", &temporario);
        let pid: u32 = aguardar_marcador(&temporario)
            .parse()
            .expect("PID sintético");
        let processo = unsafe { OpenProcess(PROCESS_SYNCHRONIZE, false, pid) }
            .expect("abrir handle de sincronização do worker sintético");
        let processo = unsafe { OwnedHandle::from_raw_handle(processo.0 as *mut std::ffi::c_void) };
        pai.terminar_abruptamente();
        let resultado = unsafe {
            WaitForSingleObject(
                HANDLE(processo.as_raw_handle() as *mut std::ffi::c_void),
                5_000,
            )
        };
        assert_eq!(
            resultado, WAIT_OBJECT_0,
            "o fechamento do Job deve terminar o worker"
        );
        let _ = fs::remove_file(temporario);
    }

    #[test]
    fn associacao_invalida_falha_fechado_com_processo_suspenso() {
        let marcador =
            std::env::temp_dir().join(format!("desktop-job-marker-{}", std::process::id()));
        let _ = fs::remove_file(&marcador);
        let comando_powershell =
            format!("Set-Content -Path '{}' -Value started", marcador.display());
        let mut comando = Command::new("powershell.exe");
        comando
            .args([
                "-NoProfile",
                "-NonInteractive",
                "-Command",
                &comando_powershell,
            ])
            .stdin(Stdio::null())
            .stdout(Stdio::null())
            .stderr(Stdio::null())
            .creation_flags(CREATE_SUSPENDED.0);
        let mut filho = comando.spawn().expect("criar processo sintético suspenso");
        let job = JobObject::criar().expect("criar job sintético");
        assert!(job.handle_e_nao_herdavel());
        assert!(associar_handle(HANDLE::default(), &filho).is_err());
        let _ = filho.kill();
        let _ = filho.wait();
        drop(job);
        assert!(
            !marcador.exists(),
            "o código do filho não deve executar antes da associação"
        );
        let _ = fs::remove_file(marcador);
    }

    fn iniciar_fixture_pai(modo: &str, marcador: &std::path::Path) -> FixturePai {
        FixturePai(
            std::process::Command::new(std::env::current_exe().expect("binário de teste"))
                .args(["--ignored", "--exact", "job::tests::fixture_pai_abrupto"])
                .env("DESKTOP_JOB_FIXTURE_MODE", modo)
                .env("DESKTOP_JOB_FIXTURE_MARKER", marcador)
                .stdin(Stdio::null())
                .stdout(Stdio::null())
                .stderr(Stdio::null())
                .spawn()
                .expect("iniciar pai sintético"),
        )
    }

    fn aguardar_marcador(caminho: &std::path::Path) -> String {
        let limite = Instant::now() + Duration::from_secs(10);
        while Instant::now() < limite {
            if let Ok(texto) = fs::read_to_string(caminho) {
                return texto;
            }
            thread::sleep(Duration::from_millis(20));
        }
        panic!("o pai sintético não publicou o marcador");
    }
}
