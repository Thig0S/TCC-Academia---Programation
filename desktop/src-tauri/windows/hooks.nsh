!define PILOTO_EXECUTAVEL "vendas-em-aberto-desktop.exe"

Var PilotoRMSession

!define MUI_CUSTOMFUNCTION_GUIINIT PilotoPreflightBeforeReinstallPage

!macro PILOTO_EXIGIR_APP_FECHADO rotulo
  System::Call 'kernel32::OpenMutexW(i 0x00100000, i 0, w "Local\VendasEmAbertoPilotoMaintenance") p .r0 ?e'
  Pop $1
  IntCmp $0 0 ${rotulo}_verificar_mutex_erro 0 0
  System::Call 'kernel32::CloseHandle(p $0)'
  MessageBox MB_ICONEXCLAMATION|MB_OK "Feche o Vendas em Aberto Piloto Desktop antes de instalar, atualizar ou desinstalar. Nenhum processo foi encerrado."
  Abort

  ${rotulo}_verificar_mutex_erro:
  IntCmp $1 2 ${rotulo}_verificar_versao_antiga
  MessageBox MB_ICONSTOP|MB_OK "Não foi possível verificar se o piloto está aberto (erro Win32 $1 ao consultar o mutex). A manutenção foi bloqueada por segurança."
  Abort

  ${rotulo}_verificar_versao_antiga:
  IfFileExists "$INSTDIR\${PILOTO_EXECUTAVEL}" 0 ${rotulo}_continuar
  !insertmacro RestartManager_StartSession $PilotoRMSession
  ${If} $PilotoRMSession == ""
    StrCpy $4 "não foi possível iniciar a sessão do Restart Manager"
    StrCpy $5 "indisponível"
    Goto ${rotulo}_falha_restart_manager
  ${EndIf}
  !insertmacro RestartManager_RegisterFile $PilotoRMSession "$INSTDIR\${PILOTO_EXECUTAVEL}"
  ${If} $0 != 0
    IntFmt $5 "%d" $0
    StrCpy $4 "não foi possível registrar o executável instalado no Restart Manager"
    !insertmacro RestartManager_EndSession $PilotoRMSession
    Goto ${rotulo}_falha_restart_manager
  ${EndIf}

  StrCpy $1 0
  StrCpy $2 0
  StrCpy $3 0
  System::Call 'RSTRTMGR::RmGetList(p $PilotoRMSession, *i .r1, *i .r2, p 0, *i .r3) i .r0'
  IntFmt $5 "%d" $0
  StrCpy $4 "a consulta de processos do Restart Manager falhou"
  !insertmacro RestartManager_EndSession $PilotoRMSession
  IntCmp $0 234 ${rotulo}_processo_antigo_ativo 0 0
  IntCmp $0 0 ${rotulo}_continuar 0 0
  Goto ${rotulo}_falha_restart_manager

  ${rotulo}_processo_antigo_ativo:
  MessageBox MB_ICONEXCLAMATION|MB_OK "Feche o Vendas em Aberto Piloto Desktop antes de instalar, atualizar ou desinstalar. Nenhum processo foi encerrado."
  Abort

  ${rotulo}_falha_restart_manager:
  MessageBox MB_ICONSTOP|MB_OK "$4 (código $5). A manutenção foi bloqueada por segurança."
  Abort

  ${rotulo}_continuar:
!macroend

Function PilotoPreflightBeforeReinstallPage
  !insertmacro PILOTO_EXIGIR_APP_FECHADO antes_da_reinstalacao
FunctionEnd

!macro NSIS_HOOK_PREINSTALL
  !insertmacro PILOTO_EXIGIR_APP_FECHADO instalar
!macroend

!macro NSIS_HOOK_PREUNINSTALL
  !insertmacro PILOTO_EXIGIR_APP_FECHADO desinstalar
!macroend
