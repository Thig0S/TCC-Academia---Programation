use std::io;

#[cfg(windows)]
mod windows_lock {
    use super::io;
    use std::os::windows::io::{AsRawHandle, FromRawHandle, OwnedHandle};

    use windows::Win32::Foundation::HANDLE;
    use windows::Win32::System::Threading::{CreateMutexW, ReleaseMutex};

    const ERRO_MUTEX_EXISTENTE: i32 = 183;

    #[link(name = "kernel32")]
    unsafe extern "system" {
        fn SetLastError(code: u32);
        fn GetLastError() -> u32;
    }

    /// Keeps the application-visible mutex alive for the process lifetime.
    pub struct MaintenanceLock(OwnedHandle);

    impl MaintenanceLock {
        pub fn adquirir() -> io::Result<Self> {
            let (resultado, codigo_erro) = unsafe {
                SetLastError(0);
                let resultado = CreateMutexW(
                    None,
                    true,
                    windows::core::w!("Local\\VendasEmAbertoPilotoMaintenance"),
                );
                let codigo_erro = GetLastError();
                (resultado, codigo_erro)
            };
            let handle = resultado.map_err(|_| erro_mutex())?;
            let handle = unsafe { OwnedHandle::from_raw_handle(handle.0 as *mut std::ffi::c_void) };

            if codigo_erro == ERRO_MUTEX_EXISTENTE as u32 {
                return Err(erro_mutex());
            }

            Ok(Self(handle))
        }
    }

    impl Drop for MaintenanceLock {
        fn drop(&mut self) {
            let handle = HANDLE(self.0.as_raw_handle() as *mut std::ffi::c_void);
            let _ = unsafe { ReleaseMutex(handle) };
        }
    }

    fn erro_mutex() -> io::Error {
        io::Error::other("O piloto já está aberto ou não foi possível bloquear a manutenção.")
    }

    #[cfg(test)]
    mod tests {
        use super::MaintenanceLock;

        #[test]
        fn mutex_impede_segundo_app_e_libera_apos_drop() {
            let primeiro = MaintenanceLock::adquirir().expect("primeiro app adquire o mutex");
            assert!(MaintenanceLock::adquirir().is_err());
            drop(primeiro);
            assert!(MaintenanceLock::adquirir().is_ok());
        }

        #[test]
        fn nome_do_mutex_coincide_com_os_hooks_nsis() {
            let hooks = include_str!("../windows/hooks.nsh");
            assert!(hooks.contains(r"Local\VendasEmAbertoPilotoMaintenance"));
        }
    }

    pub use MaintenanceLock as PublicMaintenanceLock;
}

#[cfg(windows)]
pub use windows_lock::PublicMaintenanceLock as MaintenanceLock;

#[cfg(not(windows))]
pub struct MaintenanceLock;

#[cfg(not(windows))]
impl MaintenanceLock {
    pub fn adquirir() -> io::Result<Self> {
        Ok(Self)
    }
}
