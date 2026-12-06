;@Ahk2Exe-UpdateManifest 1
;@Ahk2Exe-SetName Xyron E-Pulse
;@Ahk2Exe-SetDescription Fortnite pico antes de E y seleccion tipo Potato
;@Ahk2Exe-SetVersion 2.2.0.0
;@Ahk2Exe-SetCompanyName Xyron
;@Ahk2Exe-SetProductName Xyron E-Pulse
#Requires AutoHotkey v2.0
#SingleInstance Force
#UseHook
Persistent

; ============================================================
; XYRON E-PULSE v2.0
; Potato Mini (trigger/select) + pulso del pico antes de E
; ============================================================
global gIni      := A_AppData "\XyronMacro\EditPulse.ini"
global gLogFile  := A_AppData "\XyronMacro\EditPulse.log"

global gTriggerKey := "e"
global gSelectKey  := "p"
global gPickKey    := "MButton"
global gDelayMs    := 1
global gPickHold   := 1
global gMaxHold    := 2000
global gOrder      := 1        ; 1 = pico, P, E(mantenida) ; 2 = pico, E, P
global gEnabled    := true
global gOnlyGame   := true
global gSendMode   := "Input"

global gTriggerHotkey := ""
global gUpHotkey      := ""
global gActive       := false
global gTriggerHeld  := false
global gSelectHeld   := false
global gFireCount    := 0

global gCaptureTarget := ""
global gCaptureHook   := 0

global gKeyNames  := ["MButton", "LButton", "RButton", "XButton1", "XButton2", "None"]
global gKeyLabels := ["Rueda / medio (MButton)", "Izquierdo (LButton)", "Derecho (RButton)", "X1 / atrás (XButton1)", "X2 / adelante (XButton2)", "Ninguno"]
global gSendModes := ["Input", "Event", "Play", "InputThenPlay"]
global gModeLabels := ["Input", "Event", "Play", "InputThenPlay"]
global gOrders    := [1, 2]
global gOrderLabels := ["Pico → E mantenida → P mantenida (recomendado)", "Pico → E tap → P mantenida"]

SendMode "Input"
SetKeyDelay(0, 0)
SetMouseDelay(0)
InstallKeybdHook()
DirCreate(A_AppData "\XyronMacro")
OnExit(Cleanup)

; --- Interfaz ---------------------------------------------------------------
global App := Gui("+AlwaysOnTop -MaximizeBox", "Xyron E-Pulse v2.0")
App.BackColor := "0B0F17"
App.MarginX := 0
App.MarginY := 0

App.Add("Text", "x8 y8 w404 h40 Background0x151C28")
App.Add("Text", "x8 y8 w4 h40 Background0x6DE7FF")
global TitleText := App.Add("Text", "x22 y15 w250 h19 BackgroundTrans c6DE7FF", "XYRON E-PULSE  v2.0")
TitleText.SetFont("s10 Bold", "Segoe UI")
global StatusText := App.Add("Text", "x275 y17 w125 h16 Right BackgroundTrans c51F2A0", "● ON")
StatusText.SetFont("s7 Bold", "Segoe UI")

global EnabledBtn := App.Add("Button", "x8 y56 w195 h29", "DESACTIVAR")
EnabledBtn.SetFont("s8 Bold", "Segoe UI")
EnabledBtn.OnEvent("Click", ToggleEnabled)
global GameCheck := App.Add("CheckBox", "x213 y56 w199 h29 Checked Background0x151C28 cF4F7FA", "Solo en Fortnite")
GameCheck.SetFont("s8", "Segoe UI")
GameCheck.OnEvent("Click", (*) => ApplySettings())

App.Add("Text", "x8 y94 w404 h106 Background0x151C28")
App.Add("Text", "x20 y102 w120 h14 BackgroundTrans c94A3B8", "DISPARADOR")
App.Add("Text", "x150 y102 w120 h14 BackgroundTrans c94A3B8", "SELECCIÓN")
App.Add("Text", "x280 y102 w120 h14 BackgroundTrans c94A3B8", "BOTÓN PICO")

global TriggerField := App.Add("Text", "x20 y120 w120 h21 Center Background0x0D131E c6DE7FF", "E")
TriggerField.SetFont("s9 Bold", "Segoe UI")
global SelectField := App.Add("Text", "x150 y120 w120 h21 Center Background0x0D131E c6DE7FF", "P")
SelectField.SetFont("s9 Bold", "Segoe UI")
global PickDdl := App.Add("DropDownList", "x280 y120 w120 h21 Choose1 Background0x0D131E cF4F7FA", gKeyLabels)
PickDdl.SetFont("s8", "Segoe UI")

global TriggerCapBtn := App.Add("Button", "x20 y146 w120 h22", "CAMBIAR")
global SelectCapBtn := App.Add("Button", "x150 y146 w120 h22", "CAMBIAR")
TriggerCapBtn.SetFont("s7", "Segoe UI")
SelectCapBtn.SetFont("s7", "Segoe UI")
TriggerCapBtn.OnEvent("Click", (*) => BeginCapture("trigger"))
SelectCapBtn.OnEvent("Click", (*) => BeginCapture("select"))

App.Add("Text", "x20 y176 w120 h14 BackgroundTrans c94A3B8", "ESPERA (ms)")
App.Add("Text", "x150 y176 w120 h14 BackgroundTrans c94A3B8", "CLIC PICO (ms)")
App.Add("Text", "x280 y176 w120 h14 BackgroundTrans c94A3B8", "P MÁX (ms)")
global DelayField := App.Add("Edit", "x20 y194 w120 h20 Number Background0x0D131E cF4F7FA", "1")
global PickHoldField := App.Add("Edit", "x150 y194 w120 h20 Number Background0x0D131E cF4F7FA", "1")
global MaxHoldField := App.Add("Edit", "x280 y194 w120 h20 Number Background0x0D131E cF4F7FA", "2000")
DelayField.SetFont("s8 Bold", "Segoe UI")
PickHoldField.SetFont("s8 Bold", "Segoe UI")
MaxHoldField.SetFont("s8 Bold", "Segoe UI")

App.Add("Text", "x8 y208 w404 h44 Background0x151C28")
App.Add("Text", "x20 y215 w120 h14 BackgroundTrans c94A3B8", "ORDEN")
global OrderDdl := App.Add("DropDownList", "x20 y232 w250 Choose1 Background0x0D131E cF4F7FA", gOrderLabels)
OrderDdl.SetFont("s8", "Segoe UI")
App.Add("Text", "x280 y215 w120 h14 BackgroundTrans c94A3B8", "ENVÍO")
global ModeDdl := App.Add("DropDownList", "x280 y232 w120 Choose1 Background0x0D131E cF4F7FA", gModeLabels)
ModeDdl.SetFont("s8", "Segoe UI")

global InfoText := App.Add("Text", "x8 y260 w404 h30 BackgroundTrans c94A3B8", "E: pico → E mantenida → P mantenida. Suelta E para terminar. Ctrl+Alt+Q sale.")
InfoText.SetFont("s7", "Segoe UI")

global ApplyBtn := App.Add("Button", "x8 y296 w125 h26", "&Aplicar")
global HideBtn := App.Add("Button", "x141 y296 w125 h26", "&Ocultar")
global ExitBtn := App.Add("Button", "x274 y296 w136 h26", "&Salir")
global ResetBtn := App.Add("Button", "x8 y328 w125 h26", "&Restablecer")
global ElevateBtn := App.Add("Button", "x141 y328 w269 h26", "&Elevar a administrador (UAC)")
global TestBtn := App.Add("Button", "x8 y360 w195 h26", "&Probar secuencia")
global EventText := App.Add("Text", "x213 y360 w197 h26 Center Background0x151C28 cF4F7FA", "Sin eventos")
ApplyBtn.SetFont("s8 Bold", "Segoe UI")
HideBtn.SetFont("s8", "Segoe UI")
ExitBtn.SetFont("s8", "Segoe UI")
ResetBtn.SetFont("s8", "Segoe UI")
ElevateBtn.SetFont("s8", "Segoe UI")
TestBtn.SetFont("s8", "Segoe UI")
EventText.SetFont("s8", "Segoe UI")

ApplyBtn.OnEvent("Click", (*) => ApplySettings())
HideBtn.OnEvent("Click", (*) => App.Hide())
ExitBtn.OnEvent("Click", (*) => QuitApp())
ResetBtn.OnEvent("Click", (*) => ResetSettings())
ElevateBtn.OnEvent("Click", (*) => Elevate())
TestBtn.OnEvent("Click", (*) => TestSequence())
GameCheck.OnEvent("Click", (*) => ApplySettings())
PickDdl.OnEvent("Change", (*) => ApplySettings())
OrderDdl.OnEvent("Change", (*) => ApplySettings())
ModeDdl.OnEvent("Change", (*) => ApplySettings())
DelayField.OnEvent("Change", (*) => ApplySettings())
PickHoldField.OnEvent("Change", (*) => ApplySettings())
MaxHoldField.OnEvent("Change", (*) => ApplySettings())
App.OnEvent("Close", (*) => App.Hide())

A_TrayMenu.Add("&Mostrar", (*) => App.Show())
A_TrayMenu.Add("Activar / &desactivar", ToggleEnabled)
A_TrayMenu.Add("Abrir &log", OpenLog)
A_TrayMenu.Add()
A_TrayMenu.Default := "&Mostrar"

; --- Arranque ---------------------------------------------------------------
LoadSettings()
ApplyControls()
UpdateStatus()
ElevateBtn.Enabled := !A_IsAdmin
if A_IsAdmin
    ElevateBtn.Text := "Elevado (administrador)"
App.Show("w420 h396 Center")
RegisterTrigger()
WriteLog("START v2.2 admin=" A_IsAdmin " trig=" gTriggerKey " sel=" gSelectKey " pick=" gPickKey)

^!q::QuitApp()

; --- Macro ------------------------------------------------------------------
RegisterTrigger() {
    global gTriggerKey, gTriggerHotkey
    UnregisterTrigger()
    try {
        gTriggerHotkey := "*$" gTriggerKey
        Hotkey(gTriggerHotkey, OnTrigger, "On")
    } catch {
        gTriggerHotkey := ""
        WriteLog("ERROR no se pudo registrar el disparador " gTriggerKey)
    }
}

UnregisterTrigger() {
    global gTriggerHotkey
    if gTriggerHotkey != ""
        try Hotkey(gTriggerHotkey, "Off")
    gTriggerHotkey := ""
}

ShouldRun() {
    global gEnabled, gOnlyGame
    if !gEnabled
        return false
    if WinActive("ahk_id " App.Hwnd)
        return false
    if gOnlyGame && !IsFortniteActive()
        return false
    return true
}

IsFortniteActive() {
    if WinActive("ahk_exe FortniteClient-Win64-Shipping.exe")
        return true
    if WinActive("ahk_exe FortniteGame-Win64-Shipping.exe")
        return true
    if WinActive("ahk_exe FortniteGame.exe")
        return true
    if WinActive("ahk_exe Fortnite.exe")
        return true
    return InStr(WinGetTitle("A"), "Fortnite") > 0
}

OnTrigger(*) {
    global gActive, gFireCount, gTriggerHeld, gSelectHeld, gOrder, gTriggerKey, gSelectKey
    if gActive || !ShouldRun()
        return
    gActive := true
    gTriggerHeld := false
    gSelectHeld := false
    gFireCount++
    SetEvent("E #" gFireCount)
    WriteLog("TRIG #" gFireCount " {" WinGetTitle("A") "}")
    try {
        ; 1) sacar el pico
        SendPickaxe()
        Sleep gDelayMs
        ; 2) E pulsada y mantenida (no tap: si se suelta, el juego cierra el modo edición)
        RegisterUpHotkey()
        Send "{Blind}{" gTriggerKey " down}"
        gTriggerHeld := true
        WriteLog("TRIG_DOWN " gTriggerKey)
        Sleep gDelayMs
        if (gOrder = 2) {
            Send "{Blind}{" gTriggerKey " up}"
            gTriggerHeld := false
            WriteLog("TRIG tap " gTriggerKey)
            Sleep gDelayMs
        }
        ; 3) P pulsada y mantenida hasta soltar E
        Send "{Blind}{" gSelectKey " down}"
        gSelectHeld := true
        WriteLog("SEL_DOWN " gSelectKey)
        SetTimer(ReleaseAll, -gMaxHold)
    } catch as err {
        WriteLog("ERROR " err.Message)
        ReleaseAll()
    }
    gActive := false
    UpdateStatus()
}

RegisterUpHotkey() {
    global gUpHotkey, gTriggerKey
    try {
        gUpHotkey := "*$" gTriggerKey " up"
        Hotkey(gUpHotkey, OnTriggerUp, "On")
    } catch {
        gUpHotkey := ""
    }
}

OnTriggerUp(*) {
    ReleaseAll()
}

ReleaseAll() {
    global gTriggerHeld, gSelectHeld, gUpHotkey, gTriggerKey, gSelectKey
    SetTimer(ReleaseAll, 0)
    if gUpHotkey != "" {
        try Hotkey(gUpHotkey, "Off")
        gUpHotkey := ""
    }
    if gSelectHeld {
        Send "{Blind}{" gSelectKey " up}"
        gSelectHeld := false
        WriteLog("SEL_UP " gSelectKey)
    }
    if gTriggerHeld {
        Send "{Blind}{" gTriggerKey " up}"
        gTriggerHeld := false
        WriteLog("TRIG_UP " gTriggerKey)
    }
}

SendKeyTap(key) {
    key := StrLower(Trim(key))
    if (key = "")
        return
    SendMode(gSendMode)
    if StrLen(key) = 1
        Send "{Blind}{" key " down}"
    else
        Send "{Blind}{" key " down}"
    Sleep gDelayMs
    Send "{Blind}{" key " up}"
}

SendPickaxe() {
    global gPickKey, gPickHold, gSendMode
    if (gPickKey = "None") {
        WriteLog("PICO omitido")
        return
    }
    SendMode(gSendMode)
    Send "{" gPickKey " down}"
    if gPickHold > 0
        Sleep gPickHold
    Send "{" gPickKey " up}"
    WriteLog("PICO " gPickKey " " gPickHold "ms send=" gSendMode)
}

TestSequence() {
    SetEvent("Probando...")
    SendPickaxe()
    Sleep gDelayMs
    SendKeyTap(gSelectKey)
    SetEvent("Prueba enviada")
    WriteLog("TEST secuencia")
}

; --- Captura de teclas ------------------------------------------------------
BeginCapture(target) {
    global gCaptureTarget, gCaptureHook, gTriggerKey, TriggerCapBtn, SelectCapBtn
    UnregisterTrigger()
    gCaptureTarget := target
    TriggerCapBtn.Enabled := false
    SelectCapBtn.Enabled := false
    gCaptureHook := InputHook("V")
    gCaptureHook.NotifyNonText := true
    gCaptureHook.KeyOpt("{All}", "N")
    gCaptureHook.OnKeyDown := CaptureKeyboard
    for mouseKey in ["LButton", "RButton", "MButton", "XButton1", "XButton2"]
        try Hotkey("~*" mouseKey, CaptureMouse, "On")
    gCaptureHook.Start()
}

CaptureKeyboard(input, VK, SC) {
    key := GetKeyName(Format("vk{:02X}sc{:03X}", VK, SC))
    if key = ""
        key := Format("vk{:02X}sc{:03X}", VK, SC)
    SaveCapturedKey(key)
    input.Stop()
    gCaptureHook := 0
    FinishCapture()
}

CaptureMouse(ThisHotkey) {
    SaveCapturedKey(StrReplace(ThisHotkey, "~*", ""))
    if IsObject(gCaptureHook)
        gCaptureHook.Stop()
    gCaptureHook := 0
    FinishCapture()
}

SaveCapturedKey(key) {
    global gCaptureTarget, gTriggerKey, gSelectKey
    if gCaptureTarget = "trigger"
        gTriggerKey := key
    else
        gSelectKey := key
}

FinishCapture() {
    global TriggerField, SelectField, TriggerCapBtn, SelectCapBtn
    TriggerField.Value := FormatKey(gTriggerKey)
    SelectField.Value := FormatKey(gSelectKey)
    TriggerCapBtn.Enabled := true
    SelectCapBtn.Enabled := true
    for mouseKey in ["LButton", "RButton", "MButton", "XButton1", "XButton2"]
        try Hotkey("~*" mouseKey, CaptureMouse, "Off")
    ApplySettings()
    RegisterTrigger()
}

FormatKey(key) {
    switch StrLower(key) {
        case "lbutton": return "LEFT MOUSE"
        case "rbutton": return "RIGHT MOUSE"
        case "mbutton": return "MIDDLE MOUSE"
        case "xbutton1": return "MOUSE 4"
        case "xbutton2": return "MOUSE 5"
        case "space": return "SPACE"
        default: return StrUpper(key)
    }
}

; --- Ajustes ----------------------------------------------------------------
LoadSettings() {
    global gIni, gKeyNames, gSendModes, gOrders
    global gTriggerKey, gSelectKey, gPickKey, gDelayMs, gPickHold, gMaxHold, gOrder, gEnabled, gOnlyGame, gSendMode
    gEnabled := (IniRead(gIni, "Macro", "Enabled", "1") = "1")
    gOnlyGame := (IniRead(gIni, "Macro", "OnlyFortnite", "1") = "1")
    gTriggerKey := StrLower(Trim(IniRead(gIni, "Macro", "TriggerKey", "e")))
    gSelectKey := StrLower(Trim(IniRead(gIni, "Macro", "SelectKey", "p")))
    gPickKey := IniRead(gIni, "Macro", "PulseKey", IniRead(gIni, "Macro", "PickKey", "MButton"))
    gDelayMs := NumSetting(IniRead(gIni, "Macro", "DelayMs", "1"), 1)
    gPickHold := NumSetting(IniRead(gIni, "Macro", "HoldMs", "1"), 1)
    gMaxHold := NumSetting(IniRead(gIni, "Macro", "MaxHoldMs", "2000"), 2000)
    gOrder := NumSetting(IniRead(gIni, "Macro", "Order", "1"), 1)
    if (gTriggerKey = "")
        gTriggerKey := "e"
    if (gSelectKey = "")
        gSelectKey := "p"
    savedMode := IniRead(gIni, "Macro", "SendMode", "Input")
    gSendMode := "Input"
    for name in gSendModes
        if (name = savedMode)
            gSendMode := name
    found := false
    for name in gKeyNames
        if (name = gPickKey)
            found := true
    if !found
        gPickKey := "MButton"
}

ApplyControls() {
    global gKeyNames, gSendModes, gOrders, gOrderLabels
    global gTriggerKey, gSelectKey, gPickKey, gOrder, gSendMode
    TriggerField.Value := FormatKey(gTriggerKey)
    SelectField.Value := FormatKey(gSelectKey)
    idx := 1
    for i, name in gKeyNames
        if (name = gPickKey)
            idx := i
    PickDdl.Choose(idx)
    idx := 1
    for i, order in gOrders
        if (order = gOrder)
            idx := i
    OrderDdl.Choose(idx)
    idx := 1
    for i, name in gSendModes
        if (name = gSendMode)
            idx := i
    ModeDdl.Choose(idx)
    DelayField.Value := gDelayMs
    PickHoldField.Value := gPickHold
    MaxHoldField.Value := gMaxHold
    GameCheck.Value := gOnlyGame
}

ApplySettings() {
    global gIni, gKeyNames, gSendModes, gOrders
    global gTriggerKey, gSelectKey, gPickKey, gDelayMs, gPickHold, gMaxHold, gOrder, gEnabled, gOnlyGame, gSendMode
    global TriggerField, SelectField, gTriggerHotkey
    gOnlyGame := !!GameCheck.Value
    gPickKey := (PickDdl.Value >= 1 && PickDdl.Value <= gKeyNames.Length) ? gKeyNames[PickDdl.Value] : "MButton"
    gOrder := (OrderDdl.Value >= 1 && OrderDdl.Value <= gOrders.Length) ? gOrders[OrderDdl.Value] : 1
    gSendMode := (ModeDdl.Value >= 1 && ModeDdl.Value <= gSendModes.Length) ? gSendModes[ModeDdl.Value] : "Input"
    gDelayMs := NumSetting(DelayField.Value, 1)
    gPickHold := NumSetting(PickHoldField.Value, 1)
    gMaxHold := NumSetting(MaxHoldField.Value, 2000)
    DelayField.Value := gDelayMs
    PickHoldField.Value := gPickHold
    MaxHoldField.Value := gMaxHold
    IniWrite(gEnabled, gIni, "Macro", "Enabled")
    IniWrite(gOnlyGame, gIni, "Macro", "OnlyFortnite")
    IniWrite(gTriggerKey, gIni, "Macro", "TriggerKey")
    IniWrite(gSelectKey, gIni, "Macro", "SelectKey")
    IniWrite(gPickKey, gIni, "Macro", "PickKey")
    IniWrite(gDelayMs, gIni, "Macro", "DelayMs")
    IniWrite(gPickHold, gIni, "Macro", "HoldMs")
    IniWrite(gMaxHold, gIni, "Macro", "MaxHoldMs")
    IniWrite(gOrder, gIni, "Macro", "Order")
    IniWrite(gSendMode, gIni, "Macro", "SendMode")
    UpdateStatus()
}

NumSetting(value, fallback) {
    raw := Trim(value)
    if RegExMatch(raw, "^\d{1,5}$")
        return Min(60000, Integer(raw))
    return fallback
}

ResetSettings() {
    global gTriggerKey, gSelectKey, gPickKey, gDelayMs, gPickHold, gMaxHold, gOrder, gOnlyGame, gSendMode
    gTriggerKey := "e"
    gSelectKey := "p"
    gPickKey := "MButton"
    gDelayMs := 1
    gPickHold := 1
    gMaxHold := 2000
    gOrder := 1
    gOnlyGame := true
    gSendMode := "Input"
    ApplyControls()
    ApplySettings()
    RegisterTrigger()
}

ToggleEnabled(*) {
    global gEnabled
    gEnabled := !gEnabled
    UpdateStatus()
    IniWrite(gEnabled, gIni, "Macro", "Enabled")
}

UpdateStatus() {
    global gFireCount, gEnabled, gOnlyGame, gOrder, gTriggerKey, gSelectKey, gPickKey, EnabledBtn
    scope := (!gOnlyGame) ? "cualquiera" : ((IsFortniteActive()) ? "Fortnite=SÍ" : "Fortnite=NO")
    StatusText.Value := gEnabled ? "● ON  #" gFireCount : "● OFF  #" gFireCount
    StatusText.SetFont("c" (gEnabled ? "51F2A0" : "FF6685"))
    EnabledBtn.Text := gEnabled ? "DESACTIVAR" : "ACTIVAR"
    InfoText.Value := StrUpper(gTriggerKey) ": " gPickKey " → " StrUpper(gTriggerKey) (gOrder = 1 ? " mantenida" : " tap") " → " StrUpper(gSelectKey) " mantenida  •  " scope
}

SetEvent(text) {
    global EventText
    EventText.Value := text
}

WriteLog(text) {
    try
        FileAppend(A_YYYY "-" A_MM "-" A_DD " " A_Hour ":" A_Min ":" A_Sec "  " text "`n", gLogFile)
}

OpenLog(*) {
    if FileExist(gLogFile)
        Run '"' gLogFile '"'
    else
        MsgBox "Sin eventos todavía.", "Xyron E-Pulse", "Iconi"
}

Elevate() {
    if A_IsAdmin
        return
    Run '*runas "' A_ScriptFullPath '"'
    ExitApp()
}

Cleanup(*) {
    global gTriggerHotkey, gUpHotkey, gTriggerKey, gSelectKey
    if gSelectHeld
        Send "{Blind}{" gSelectKey " up}"
    if gTriggerHeld
        Send "{Blind}{" gTriggerKey " up}"
    if gTriggerHotkey != ""
        try Hotkey(gTriggerHotkey, "Off")
    if gUpHotkey != ""
        try Hotkey(gUpHotkey, "Off")
    if IsObject(gCaptureHook)
        gCaptureHook.Stop()
}

QuitApp() {
    ExitApp()
}
