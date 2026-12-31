param([switch]$NoInstall,[string]$InstallDir='D:\Apps\PolarSignal')
$ErrorActionPreference='Stop'
Add-Type -Path "$PSHOME\Microsoft.CodeAnalysis.dll"
Add-Type -Path "$PSHOME\Microsoft.CodeAnalysis.CSharp.dll"
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if(!(Test-Path $fx)){throw "Framework64 not found: $fx"}
$refs=[Collections.Generic.List[Microsoft.CodeAnalysis.MetadataReference]]::new()
$files=@(
 "$fx\mscorlib.dll","$fx\System.dll","$fx\System.Core.dll","$fx\System.Drawing.dll","$fx\System.Xml.dll",
 "$fx\System.Web.Extensions.dll","$fx\System.Windows.Forms.dll","$fx\System.Xaml.dll",
 "$fx\WPF\WindowsBase.dll","$fx\WPF\PresentationCore.dll","$fx\WPF\PresentationFramework.dll"
)
foreach($f in $files){if(!(Test-Path $f)){throw "Missing reference: $f"};$refs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($f))}
$source=Join-Path $PSScriptRoot 'Editor\PolarPanelEditor.cs'
$tree=[Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($source),$null,'PolarPanelEditor.cs')
$opts=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::WindowsApplication)
$comp=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('PolarPanelEditor',[Microsoft.CodeAnalysis.SyntaxTree[]]@($tree),$refs,$opts)
$ms=[IO.MemoryStream]::new();$res=$comp.Emit($ms)
if(!$res.Success){$res.Diagnostics|ForEach-Object { if($_.Severity -eq 'Error'){ $_.ToString() } }; throw 'Compile failed'}
$root=Split-Path $PSScriptRoot
$out=Join-Path $root 'Build\PolarPanelEditor.exe'
if(Test-Path $out){Copy-Item $out (Join-Path $root 'Build\PolarPanelEditor.prev.exe') -Force}
[IO.File]::WriteAllBytes($out,$ms.ToArray())
Write-Host ("Built {0} ({1} bytes)" -f $out,$ms.Length)
if(!$NoInstall){
 $dest=Join-Path $InstallDir 'PolarPanelEditor.exe'
 if(Test-Path $InstallDir){
  $locked=$false
  foreach($t in 8..1){
   try{Copy-Item $out $dest -Force;$locked=$false;break}catch{$locked=$true;Start-Sleep -Milliseconds 400}
  }
  if($locked){throw "Could not replace $dest (file is in use?)"}
  Write-Host "Installed $dest"
 }
}
