param([Parameter(Mandatory=$true)][string]$EnginePath)
$ErrorActionPreference='Stop'
$engine=[IO.Path]::GetFullPath($EnginePath)
if(-not(Test-Path -LiteralPath $engine)){throw "Engine not found: $engine"}
function Start-Probe([bool]$enabled){
    $info=[Diagnostics.ProcessStartInfo]::new($engine)
    if([IO.Path]::GetExtension($engine) -eq '.dll'){
        $info.FileName='dotnet';$info.ArgumentList.Add($engine)
    }
    $info.UseShellExecute=$false;$info.CreateNoWindow=$true
    $info.RedirectStandardInput=$true;$info.RedirectStandardOutput=$true
    $info.WorkingDirectory=[IO.Path]::GetDirectoryName($engine)
    $process=[Diagnostics.Process]::Start($info)
    try {
        $options=@{ImmediateWin=$enabled.ToString();ImmediateDefense='False';DoubleThreat='False';PreemptiveDefense='False'}
        $process.StandardInput.WriteLine((@{type='hello';protocol='renju-json-v1';options=$options}|ConvertTo-Json -Compress))
        $ready=Read-Reply $process
        if($ready.type -ne 'ready' -or $ready.acceptedOptions.ImmediateWin -ne $enabled.ToString()){throw 'ImmediateWin was not acknowledged'}
        return $process
    } catch {if(-not $process.HasExited){$process.Kill($true)};$process.Dispose();throw}
}
function Read-Reply($process){
    $read=$process.StandardOutput.ReadLineAsync()
    if(-not $read.Wait(15000)){throw 'Engine response timed out'}
    if($null -eq $read.Result){throw 'Engine closed output'}
    $response=$read.Result|ConvertFrom-Json
    if($response.type -eq 'error'){throw $response.message}
    return $response
}
# Black has four contiguous stones; white has four with an internal gap.
$fixtures=@(
    @{name='black';moves=@(@(7,7),@(0,0),@(8,7),@(0,1),@(9,7),@(0,2),@(10,7),@(2,2));wins=@('6,7','11,7')},
    @{name='white gap';moves=@(@(7,7),@(3,3),@(12,12),@(4,3),@(12,10),@(6,3),@(10,12),@(7,3),@(10,10));wins=@('5,3')}
)
$rows=@()
foreach($enabled in @($true,$false)){
    $process=Start-Probe $enabled
    try {
        foreach($fixture in $fixtures){
            $wins=0;$count=32
            for($sample=0;$sample -lt $count;$sample++){
                $moves=@($fixture.moves|ForEach-Object {@{x=$_[0];y=$_[1]}})
                $process.StandardInput.WriteLine((@{type='go';moves=$moves}|ConvertTo-Json -Depth 5 -Compress))
                $reply=Read-Reply $process
                if($reply.type -ne 'bestmove'){throw 'Expected bestmove'}
                if("$($reply.move.x),$($reply.move.y)" -in $fixture.wins){$wins++}
            }
            if($enabled -and $wins -ne $count){throw "ImmediateWin missed $($fixture.name)"}
            # Off removes the priority search, not winning moves from legal candidates.
            $rows+= [pscustomobject]@{ImmediateWin=$enabled;Fixture=$fixture.name;Samples=$count;WinningMoves=$wins}
        }
    } finally {
        if(-not $process.HasExited){$process.StandardInput.WriteLine('{"type":"quit"}');if(-not $process.WaitForExit(3000)){$process.Kill($true)}}
        $process.Dispose()
    }
}
$rows|Format-Table -AutoSize
Write-Output ('ENGINE_SHA256='+ (Get-FileHash -LiteralPath $engine -Algorithm SHA256).Hash)
