param([string]$Text,[switch]$Close)
$ErrorActionPreference='Stop'
$headers=@{Authorization='Bearer '+[Net.NetworkCredential]::new('local',((Get-Content (Join-Path $env:LOCALAPPDATA 'OpenRayneo.key'))|ConvertTo-SecureString)).Password}
function Read-Deck {Invoke-RestMethod -Uri http://127.0.0.1:8769/status -Headers $headers -NoProxy -MaximumRedirection 0 -TimeoutSec 4}
function Send-Page($obj){Invoke-RestMethod -Uri http://127.0.0.1:8769/ui -Headers $headers -NoProxy -MaximumRedirection 0 -TimeoutSec 4 -Method Post -ContentType 'application/json;charset=utf-8' -Body ([Text.Encoding]::UTF8.GetBytes(($obj|ConvertTo-Json -Depth 9 -Compress)))}
$s=Read-Deck
$old=@($s.cards|Where-Object {$_.id -match '^dragon-read-[0-9]+$' -and $_.template -eq 'dragon-reader'})
if(!$Close){
 if(!$s.connected -or $s.wire -ne 2){throw '眼镜未连接'}
 $lines=@(foreach($paragraph in ($Text -split '\r?\n')){
  $t=$paragraph.Trim()
  while($t.Length -gt 0){
   $n=[Math]::Min(19,$t.Length)
   if($n -lt $t.Length){
    for($k=$n;$k -ge 12;$k--){if('，。、！？；：」』'.Contains([string]$t[$k-1])){$n=$k;break}}
    if([char]::IsHighSurrogate($t[$n-1])){$n--}
    if('，。、！？；：」』'.Contains([string]$t[$n])){$n++}
   }
   $t.Substring(0,$n);$t=$t.Substring($n).TrimStart()
  }
 })
 $total=[int][math]::Ceiling($lines.Count/2)
 if(!$total -or $total -gt (16-$s.cards.Count+$old.Count)){throw '内容为空或超出卡片上限，请分段发送'}
 $layout=@{name='dragon-reader';version=1;fields=@{first='string';second='string';page='string'};nodes=@(@{kind='text';x=26;y=10;w=428;size=18;bind='first'},@{kind='text';x=26;y=35;w=428;size=18;bind='second'},@{kind='text';x=447;y=10;w=71;size=18;align='right';tone='muted';bind='page'},@{kind='path';x=500;y=45;points=@(0,-7,1,-1,6,0,1,1,0,7,-1,1,-6,0,-1,-1,0,-7);tone='muted'})}
 if(!($s.templates|Where-Object {$_.name -eq 'dragon-reader' -and $_.version -eq 1})){Send-Page @{type='ui.define';layout=$layout}|Out-Null}
}
foreach($c in $old){Send-Page @{type='ui.unmount';id=$c.id;rev=$c.rev}|Out-Null}
if($Close){return}
for($i=1;$i -le $total;$i++){
 $data=@{first=$lines[2*$i-2];second=[string]$lines[2*$i-1];page="$i/$total"}
 $res=Send-Page @{type='ui.present';id="dragon-read-$i";template='dragon-reader';version=1;title="阅读 $i/$total";data=$data}
 if($i -eq 1){$rev=$res.rev}
}
Send-Page @{type='ui.focus';id='dragon-read-1';rev=$rev}|Out-Null
Start-Sleep -Milliseconds 900
$s=Read-Deck
$s.cards.id -join ','
$s.applied
