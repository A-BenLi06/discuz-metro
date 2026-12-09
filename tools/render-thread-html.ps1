$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8

$exe = 'C:\Users\ben_l\Documents\Coding\discuz-metro\src\DiscuzAssistant.Windows\bin\AnyCPU\Release\DiscuzAssistant.Windows.exe'
$asm = [System.Reflection.Assembly]::LoadFrom($exe)

# 取模拟帖子数据
$r = Invoke-WebRequest -Uri 'https://nose-simpson-donations-catherine.trycloudflare.com/api/mobile/index.php?version=4&module=thread&tid=501&page=1' -UseBasicParsing -TimeoutSec 20
$json = $r.Content | ConvertFrom-Json
$v = $json.Variables

# 模拟 DiscuzApi.GetThreadAsync 的解析
function New-Post([object]$o, [int]$floor) {
    $p = New-Object DiscuzAssistant.Models.PostItem
    $p.Pid = $o.pid
    $p.Author = $o.author
    $p.AuthorId = $o.authorid
    $p.Time = [DateTime]::Now
    $p.Floor = $floor
    $p.Html = $o.message
    $p.IsOp = ($o.first -eq '1')
    return $p
}

$detail = New-Object DiscuzAssistant.Models.ThreadDetail
$detail.Tid = '501'
$detail.Subject = $v.thread.subject
$detail.ForumName = $v.forum.name
$detail.Author = $v.thread.author
$detail.Replies = [int]$v.thread.replies
$detail.Views = [int]$v.thread.views
$detail.Page = 1
$detail.PerPage = [int]$v.ppp
$total = $detail.Replies + 1
$detail.PageCount = [Math]::Max(1, [int][Math]::Ceiling($total / [double]$detail.PerPage))

$i = 0
foreach ($o in $v.postlist) {
    $i++
    $detail.Posts.Add((New-Post $o $i))
}

# 调用生产 HtmlComposer.ComposeThread
$composer = $asm.GetType('DiscuzAssistant.Services.HtmlComposer')
$mi = $composer.GetMethod("ComposeThread"); $html = $mi.Invoke($null, [object[]]@($detail.PSObject.BaseObject, [string]"https://nose-simpson-donations-catherine.trycloudflare.com"))
[System.IO.File]::WriteAllText('C:\Users\ben_l\Documents\Coding\discuz-metro\build\thread-render.html', $html, (New-Object System.Text.UTF8Encoding($false)))
Write-Host ('HTML written: ' + $html.Length + ' chars, posts=' + $detail.Posts.Count)
