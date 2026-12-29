namespace WinContextMenuEditor.Application.Commands;

/// <summary>What PowerShell does for the ready-made commands that need more than a line. Nothing that is there is ever written over, and what goes wrong is told in the
/// words of Windows, since the command has to work without this app.</summary>
/// <remarks>Each has the paths of what was clicked in <c>$p</c>. A quotation mark would end the script.</remarks>
internal static class ReadyMadeScripts
{
    private const string Imaging = "[Windows.Media.Imaging.";

    /// <summary>The number of an error of Windows: the clipboard holds something else.</summary>
    private const string NothingToPaste = "-2147221037"; // CLIPBRD_E_BAD_DATA

    /// <summary>Gives <c>$o</c> a name in the folder <c>$d</c> that is not taken yet.</summary>
    private const string FindFreeName = "$j=0; do{$j++; $o=[IO.Path]::Combine($d,$n+$(if($j -gt 1){' ('+$j+')'})+$t)}while(Test-Path -LiteralPath $o); ";

    private const string KeepError = "catch{$x=$_.Exception; if($x.InnerException){$x=$x.InnerException}; $e+=[IO.Path]::GetFileName($f)+': '+$x.Message}";
    private const string TellErrors = "; if($e){[void][Windows.Forms.MessageBox]::Show($e -join [char]10)}";

    private const string OpenPicture =
        $"$b={Imaging}BitmapDecoder]::Create([IO.MemoryStream]::new([IO.File]::ReadAllBytes($f)),'PreservePixelFormat','OnLoad'); $i=$b.Frames[0]; ";

    /// <summary>Two of these may run at once, and look for the same name.</summary>
    private const string SavePicture =
        "$s=[IO.MemoryStream]::new(); $c.Save($s); for($j=1;;$j++){$o=[IO.Path]::Combine([IO.Path]::GetDirectoryName($f),$n+$(if($j -gt 1){' ('+$j+')'})+$t); "
        + "try{$w=[IO.File]::Open($o,'CreateNew'); break}catch{if(!(Test-Path -LiteralPath $o)){throw}}}; $s.WriteTo($w); $w.Close()";

    /// <summary>How the points of a picture are turned by each of the eight values of its orientation, and by none.</summary>
    private const string Turns = "('1,0,0,1','1,0,0,1','-1,0,0,1','-1,0,0,-1','1,0,0,-1','0,1,1,0','0,1,-1,0','0,-1,-1,0','0,-1,1,0')";

    public static string PasteAsLink { get; } =
        "Add-Type -AssemblyName System.Windows.Forms; $e=@(); $q=[char]34; $d=$p; $l=@([Windows.Forms.Clipboard]::GetFileDropList()); "
        + $"if(!$l){{$e+=[ComponentModel.Win32Exception]::new({NothingToPaste}).Message}}; "
        // A link to nothing could be made as well.
        + "foreach($f in $l){try{if(!(Test-Path -LiteralPath $f)){throw [ComponentModel.Win32Exception]::new(2)}; $n=[IO.Path]::GetFileName($f); if(!$n){$n=$f.Substring(0,1)}; $t=''; "
        + "if([IO.File]::Exists($f)){$t=[IO.Path]::GetExtension($n); $n=[IO.Path]::GetFileNameWithoutExtension($n)}; "
        + FindFreeName
        // In variables, so that cmd takes nothing in the names for its own.
        + "foreach($k in $(if([IO.Directory]::Exists($f)){'/j','/d'}else{'/h',''})){"
        + @"$i=[Diagnostics.ProcessStartInfo]::new($env:SystemRoot+'\System32\cmd.exe','/d /v:on /c mklink '+$k+' '+$q+'!L!'+$q+' '+$q+'!T!'+$q); "
        + "$i.UseShellExecute=$false; $i.CreateNoWindow=$true; $i.RedirectStandardError=$true; $i.EnvironmentVariables['L']=$o; $i.EnvironmentVariables['T']=$f; "
        + "$r=[Diagnostics.Process]::Start($i); $m=$r.StandardError.ReadToEnd().Trim(); $r.WaitForExit(); if(!$r.ExitCode){$m=''; break}}; "
        + $"if($m){{throw $m}}}}{KeepError}}}{TellErrors}";

    public static string MoveToNewFolder { get; } =
        "Add-Type -AssemblyName Microsoft.VisualBasic,System.Windows.Forms; $ErrorActionPreference='Stop'; $e=@(); $f=$p[0]; $t=''; "
        + "try{$d=[IO.Path]::GetDirectoryName($f); $h=[IO.Path]::GetFileName($f); $n=$(if([IO.Directory]::Exists($f)){$h}else{[IO.Path]::GetFileNameWithoutExtension($f)}); "
        + "if($p.Length -gt 1){$h+=' +'+($p.Length-1)}; $n=[Microsoft.VisualBasic.Interaction]::InputBox($d,$h,$n).Trim(); "
        + $"if($n){{{FindFreeName}[void][IO.Directory]::CreateDirectory($o); "
        + "foreach($f in $p){try{$t=[IO.Path]::Combine($o,[IO.Path]::GetFileName($f)); if([IO.Directory]::Exists($f)){[IO.Directory]::Move($f,$t)}else{[IO.File]::Move($f,$t)}}"
        + $"{KeepError}}}; if(!@([IO.Directory]::GetFileSystemEntries($o))){{[IO.Directory]::Delete($o)}}}}}}{KeepError}{TellErrors}";

    public static string Unblock { get; } = ForEach("System.Windows.Forms", "Unblock-File -LiteralPath $f");

    /// <summary>Tells the programs that run, or the taskbar stays as it was.</summary>
    public static string SwitchTheme { get; } =
        @"$k='HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'; $n=[int]((Get-ItemProperty $k).AppsUseLightTheme -eq 0); "
        + "foreach($v in 'AppsUseLightTheme','SystemUsesLightTheme'){Set-ItemProperty $k $v $n -Type DWord}; $r=[IntPtr]::Zero; "
        + "$t=Add-Type -PassThru -Namespace W -Name M -MemberDefinition ('[DllImport(~user32.dll~,CharSet=CharSet.Unicode)] public static extern IntPtr SendMessageTimeout(IntPtr w,int m,IntPtr p,string l,int f,int t,out IntPtr r);' -replace '~',[char]34); "
        + "[void]$t::SendMessageTimeout([IntPtr]0xffff,0x1a,[IntPtr]::Zero,'ImmersiveColorSet',2,1000,[ref]$r)"; // to all windows: WM_SETTINGCHANGE, SMTO_ABORTIFHUNG

    /// <summary>Makes a smaller picture of the same kind beside it, named by its longer side. What the camera has written goes along, and with it which side is up.</summary>
    /// <param name="scale">What it is multiplied with. The longer side is in <c>$m</c>.</param>
    public static string Resize(string scale) => ForEach(
        "PresentationCore,System.Windows.Forms",
        $"{OpenPicture}$m=[Math]::Max($i.PixelWidth,$i.PixelHeight); $k={scale}; $n=[IO.Path]::GetFileNameWithoutExtension($f)+' '+[Math]::Round($m*$k); $t=[IO.Path]::GetExtension($f); "
        + $"$c={Imaging}BitmapEncoder]::Create($b.CodecInfo.ContainerFormat); if($c.QualityLevel){{$c.QualityLevel=90}}; "
        + $"$c.Frames.Add({Imaging}BitmapFrame]::Create({Imaging}TransformedBitmap]::new($i,[Windows.Media.ScaleTransform]::new($k,$k)),$null,$i.Metadata,$i.ColorContexts)); {SavePicture}");

    /// <summary>Makes a picture of another kind beside it, turned the right way. What is one already is left alone.</summary>
    public static string Convert(bool toJpeg)
    {
        var (name, extension, same) = toJpeg ? ("Jpeg", "jpg", "jpe?g") : ("Png", "png", "png");

        // A JPEG has no transparency: without this it would become black.
        const string onWhite = "if(''+$i.Format -match 'bgra|rgba|indexed'){$v=[Windows.Media.DrawingVisual]::new(); $g=$v.RenderOpen(); $z=[Windows.Rect]::new(0,0,$i.PixelWidth,$i.PixelHeight); "
            + "$g.DrawRectangle([Windows.Media.Brushes]::White,$null,$z); $g.DrawImage($i,$z); $g.Close(); "
            + $"$y={Imaging}RenderTargetBitmap]::new($i.PixelWidth,$i.PixelHeight,96,96,[Windows.Media.PixelFormats]::Pbgra32); $y.Render($v)}}; ";

        return ForEach(
            "PresentationCore,System.Windows.Forms",
            $"if($f -match '\\.{same}$'){{continue}}; {OpenPicture}$y=$i; {(toJpeg ? onWhite : "")}"
            // Windows has turned these itself.
            + "$q=0; if($f -notmatch '\\.(hei[cf]|avif)$'){try{$q=[int]$i.Metadata.GetQuery('System.Photo.Orientation')}catch{}}; "
            + $"$h={Imaging}BitmapMetadata]::new('{extension}'); foreach($k in 'DateTaken','CameraManufacturer','CameraModel'){{$k='System.Photo.'+$k; try{{$h.SetQuery($k,$i.Metadata.GetQuery($k))}}catch{{}}}}; "
            + $"$c={Imaging}{name}BitmapEncoder]::new(); if($c.QualityLevel){{$c.QualityLevel=90}}; "
            + $"$c.Frames.Add({Imaging}BitmapFrame]::Create({Imaging}TransformedBitmap]::new($y,[Windows.Media.Transform]::Parse({Turns}[$q]+',0,0')),$null,$h,$i.ColorContexts)); "
            + $"$n=[IO.Path]::GetFileNameWithoutExtension($f); $t='.{extension}'; {SavePicture}");
    }

    /// <summary>One that fails does not keep the others from being done.</summary>
    private static string ForEach(string assemblies, string script) =>
        $"Add-Type -AssemblyName {assemblies}; $ErrorActionPreference='Stop'; $e=@(); foreach($f in $p){{try{{{script}}}{KeepError}}}{TellErrors}";
}
