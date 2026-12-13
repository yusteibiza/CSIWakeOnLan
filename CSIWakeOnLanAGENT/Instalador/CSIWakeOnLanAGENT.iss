#define MiApp "CSIWakeOnLan AGENT"
#define MiVersion "1.0.0"

[Setup]
AppId={{F5F61747-8A21-4FBF-BA98-06175919108F}
AppName={#MiApp}
AppVersion={#MiVersion}
AppVerName={#MiApp} {#MiVersion}
AppPublisher=CSI Software de Gestión
AppPublisherURL=https://github.com/yusteibiza/CSIWakeOnLan
DefaultDirName={autopf}\CSIWakeOnLanAGENT
DefaultGroupName={#MiApp}
DisableProgramGroupPage=yes
OutputDir=..\..\dist
OutputBaseFilename=CSIWakeOnLanAGENT-Setup
SetupIconFile=..\Assets\CSIWakeOnLan.ico
UninstallDisplayIcon={app}\CSIWakeOnLanAGENT.exe
UninstallDisplayName={#MiApp}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
CloseApplications=yes
RestartApplications=no
VersionInfoVersion=1.0.0.0
VersionInfoCompany=CSI Software de Gestión
VersionInfoDescription=Instalador de CSIWakeOnLan AGENT
VersionInfoProductName={#MiApp}

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "desktopicon"; Description: "Crear un acceso directo en el escritorio"; GroupDescription: "Accesos directos:"

[Files]
Source: "..\publish-single\CSIWakeOnLanAGENT.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MiApp}"; Filename: "{app}\CSIWakeOnLanAGENT.exe"; WorkingDir: "{app}"
Name: "{group}\Desinstalar {#MiApp}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MiApp}"; Filename: "{app}\CSIWakeOnLanAGENT.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\CSIWakeOnLanAGENT.exe"; Description: "Abrir la configuración del agente"; Flags: postinstall nowait skipifsilent

[UninstallRun]
Filename: "{sys}\net.exe"; Parameters: "stop CSIWakeOnLanAGENT /y"; Flags: runhidden waituntilterminated; RunOnceId: "PararServicio"
Filename: "{sys}\sc.exe"; Parameters: "delete CSIWakeOnLanAGENT"; Flags: runhidden waituntilterminated; RunOnceId: "BorrarServicio"
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""CSIWakeOnLan AGENT"""; Flags: runhidden waituntilterminated; RunOnceId: "BorrarFirewall"

[UninstallDelete]
Type: files; Name: "{app}\token.txt"
Type: filesandordirs; Name: "{commonappdata}\CSIWakeOnLanAGENT"

[Code]
var
  PaginaDatos: TInputQueryWizardPage;
  Puerto: Integer;
  Token: String;

function ValorParametro(const Nombre: String): String;
var
  i: Integer;
  s, prefijo: String;
begin
  Result := '';
  prefijo := '/' + Uppercase(Nombre) + '=';
  for i := 1 to ParamCount do
  begin
    s := ParamStr(i);
    if Pos(prefijo, Uppercase(s)) = 1 then
    begin
      Result := Copy(s, Length(prefijo) + 1, Length(s));
      Exit;
    end;
  end;
end;

function HexDigito(n: Integer): Char;
begin
  if n < 10 then
    Result := Chr(Ord('0') + n)
  else
    Result := Chr(Ord('A') + n - 10);
end;

function NuevoToken: String;
var
  i: Integer;
  base: String;
begin
  base := GetDateTimeString('yyyymmddhhnnss', '-', ':');
  Result := '';
  for i := 1 to 32 do
    if i <= Length(base) then
      Result := Result + base[i]
    else
      Result := Result + HexDigito(Random(16));
end;

function EsCaracterValido(c: Char): Boolean;
begin
  Result := ((c >= 'A') and (c <= 'Z')) or
            ((c >= 'a') and (c <= 'z')) or
            ((c >= '0') and (c <= '9')) or
            (c = '-') or (c = '_') or (c = '.');
end;

function LimpiarToken(const Texto: String): String;
var
  i: Integer;
begin
  Result := '';
  for i := 1 to Length(Texto) do
    if EsCaracterValido(Texto[i]) then
      Result := Result + Texto[i];
end;

procedure InitializeWizard;
var
  valor: Integer;
  texto: String;
begin
  Puerto := 5060;
  Token := NuevoToken;
  texto := ValorParametro('PORT');
  if texto <> '' then
  begin
    valor := StrToIntDef(texto, -1);
    if (valor >= 1) and (valor <= 65535) then Puerto := valor;
  end;
  texto := ValorParametro('TOKEN');
  if texto <> '' then
  begin
    Token := LimpiarToken(texto);
    if Length(Token) < 8 then Token := NuevoToken;
  end;

  PaginaDatos := CreateInputQueryPage(wpSelectDir,
    'Configuración del agente',
    'Puerto y token',
    'Indica el puerto y el token. Deben coincidir con CSIWakeOnLan, en Opciones > Apagado.');
  PaginaDatos.Add('Puerto:', False);
  PaginaDatos.Add('Token:', False);
  PaginaDatos.Edits[0].Text := IntToStr(Puerto);
  PaginaDatos.Edits[0].MaxLength := 5;
  PaginaDatos.Edits[1].Text := Token;
  PaginaDatos.Edits[1].MaxLength := 128;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if CurPageID = PaginaDatos.ID then
  begin
    Puerto := StrToIntDef(Trim(PaginaDatos.Edits[0].Text), -1);
    if (Puerto < 1) or (Puerto > 65535) then
    begin
      MsgBox('El puerto debe ser un número entre 1 y 65535.', mbError, MB_OK);
      Result := False;
      Exit;
    end;
    Token := LimpiarToken(Trim(PaginaDatos.Edits[1].Text));
    if Length(Token) < 8 then
    begin
      MsgBox('El token debe tener al menos 8 caracteres (letras, números, guiones o puntos).', mbError, MB_OK);
      Result := False;
    end;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  codigo: Integer;
begin
  Result := '';
  NeedsRestart := False;
  Exec(ExpandConstant('{sys}\net.exe'), 'stop CSIWakeOnLanAGENT /y', '', SW_HIDE, ewWaitUntilTerminated, codigo);
  Sleep(800);
  Exec(ExpandConstant('{sys}\sc.exe'), 'delete CSIWakeOnLanAGENT', '', SW_HIDE, ewWaitUntilTerminated, codigo);
  Sleep(800);
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  carpeta, contenido, exe, sc, netsh: String;
  codigo: Integer;
  correcto: Boolean;
begin
  if CurStep = ssPostInstall then
  begin
    carpeta := ExpandConstant('{commonappdata}\CSIWakeOnLanAGENT');
    ForceDirectories(carpeta);
    contenido := '{"Puerto":' + IntToStr(Puerto) + ',"Token":"' + Token + '"}';
    SaveStringToFile(carpeta + '\agente.json', contenido, False);
    SaveStringToFile(ExpandConstant('{app}\token.txt'),
      'CSIWakeOnLan AGENT' + #13#10 +
      'Puerto: ' + IntToStr(Puerto) + #13#10 +
      'Token: ' + Token + #13#10 + #13#10 +
      'Copia el puerto y el token en CSIWakeOnLan > Opciones > Apagado.', False);

    exe := ExpandConstant('{app}\CSIWakeOnLanAGENT.exe');
    sc := ExpandConstant('{sys}\sc.exe');
    netsh := ExpandConstant('{sys}\netsh.exe');

    correcto := Exec(sc, 'create CSIWakeOnLanAGENT binPath= ' + #34 + exe + #34 +
      ' start= auto DisplayName= ' + #34 + 'CSIWakeOnLan AGENT' + #34, '', SW_HIDE, ewWaitUntilTerminated, codigo);
    if (not correcto) or (codigo <> 0) then
    begin
      MsgBox('No se pudo crear el servicio. Código: ' + IntToStr(codigo) + #13#10 +
        'Puedes instalarlo desde la ventana del agente.', mbError, MB_OK);
      Exit;
    end;
    Exec(sc, 'description CSIWakeOnLanAGENT "Agente de apagado remoto de CSIWakeOnLan"', '', SW_HIDE, ewWaitUntilTerminated, codigo);
    Exec(sc, 'failure CSIWakeOnLanAGENT reset= 86400 actions= restart/5000/restart/5000/restart/5000', '', SW_HIDE, ewWaitUntilTerminated, codigo);
    Exec(netsh, 'advfirewall firewall delete rule name="CSIWakeOnLan AGENT"', '', SW_HIDE, ewWaitUntilTerminated, codigo);
    Exec(netsh, 'advfirewall firewall add rule name="CSIWakeOnLan AGENT" dir=in action=allow protocol=TCP localport=' + IntToStr(Puerto) + ' profile=private', '', SW_HIDE, ewWaitUntilTerminated, codigo);
    Exec(sc, 'start CSIWakeOnLanAGENT', '', SW_HIDE, ewWaitUntilTerminated, codigo);

    WizardForm.FinishedLabel.Caption :=
      'CSIWakeOnLan AGENT se ha instalado como servicio.' + #13#10#13#10 +
      'Puerto: ' + IntToStr(Puerto) + #13#10 +
      'Token: ' + Token + #13#10#13#10 +
      'Copia estos datos en CSIWakeOnLan > Opciones > Apagado.' + #13#10 +
      'También están en la carpeta de instalación (token.txt).';
  end;
end;
