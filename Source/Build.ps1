param([string]$name='Signal')
$ErrorActionPreference='Stop'
Add-Type -Path "$PSHOME\Microsoft.CodeAnalysis.dll"
Add-Type -Path "$PSHOME\Microsoft.CodeAnalysis.CSharp.dll"
$refs=[Collections.Generic.List[Microsoft.CodeAnalysis.MetadataReference]]::new()
$paths=@{}
foreach($dir in 'Microsoft.NETCore.App','Microsoft.WindowsDesktop.App'){
foreach($f in Get-ChildItem "$env:ProgramFiles\dotnet\shared\$dir\10.0.16" -Filter '*.dll'){
 try{$null=[Reflection.AssemblyName]::GetAssemblyName($f.FullName);$paths[$f.Name]=$f.FullName}catch{}
}}
foreach($dll in $paths.Values){$refs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($dll))}
$tree=Get-ChildItem "$PSScriptRoot\*.cs"|ForEach-Object {[Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($_.FullName),$null,$_.Name)}
$opts=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::WindowsApplication)
$comp=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create($name,[Microsoft.CodeAnalysis.SyntaxTree[]]@($tree),$refs,$opts)
$ms=[IO.MemoryStream]::new();$res=$comp.Emit($ms)
if(!$res.Success){$res.Diagnostics|ForEach-Object ToString; throw 'Compile failed'}
$path=Join-Path (Split-Path $PSScriptRoot) Build
if(Test-Path "$path\$name.dll"){throw 'exists'}
[IO.File]::WriteAllBytes("$path\$name.dll",$ms.ToArray())
[IO.File]::WriteAllText("$path\$name.runtimeconfig.json",'{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.WindowsDesktop.App","version":"10.0.0"}}}')
