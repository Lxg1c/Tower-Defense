# Read the three live campaign routes after running their explicit PlayMode tests.
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../TestResults/Tempo'
$routes = [ordered]@{
    'EarlyNormal' = 'Normal · без навыков'
    'RosterHardSquadTrained' = 'Hard · здоровье +15%'
    'BudgetNightmareMeleeTrained' = 'Nightmare · здоровье +15%, урон +10%'
}
$labels = @{Ratusha='Узел'; Mine='Шахта'; 'Cannon Turret'='Пушка'; 'Barracks / Melee'='Ближняя казарма'}
$panels = foreach ($key in $routes.Keys) {
    $dir = "$root/StageTwo$key"
    $waves = @(Import-Csv "$dir/waves.csv")
    $orders = @(Import-Csv "$dir/buildings.csv")
    if ($waves.Count -eq 0 -or $waves[-1].phase -notin 'Defeated','AllCompleted') {throw "Incomplete $key"}
    $outcome = if ($waves[-1].phase -eq 'AllCompleted') { 'Победа' } else { 'Поражение' }
    $balance = 8
    $pads = @{}
    $index = 0
    $rows = foreach ($wave in $waves) {
        $index++
        if ([int]$wave.wave -ne $index) {throw "$key missing wave $index"}
        $start = $balance
        $list = foreach ($order in $orders | Where-Object wave -eq $index) {
            if ($balance -ne [int]$order.before) {throw "$key wave $index balance mismatch"}
            $price = $balance - [int]$order.after
            $balance = [int]$order.after
            $label = $labels[$order.option]
            if (!$label -or $price -le 0 -or $balance -lt 0) {throw "$key unknown order"}
            if ($pads.ContainsKey($order.pad)) { $label = "Улучшение · $label" }
            $pads[$order.pad] = $true
            $cell = [regex]::Match($order.pad, '\[\d+,\d+\]').Value
            "<li>$label <small>$cell</small> <strong>−$price</strong></li>"
        }
        $extra = $balance - [int]$wave.credits
        if ($extra -lt 0 -or ($extra -gt 0 -and $index -ne 5)) {throw "$key wave $index unexplained spend"}
        if ($extra -gt 0) { $list += "<li>Ловушки <strong>−$extra</strong></li>" }
        $balance = [int]$wave.creditsAfter
        $minimum = [int][double]$wave.coreMinHP
        $maximum = [int][double]$wave.coreMaxHP
        $income = if ($wave.phase -eq 'Defeated') {'—'} else {[int]$wave.mineIncome}
        "<tr><td>$index</td><td>$start</td><td><ul>$list</ul></td><td>$($wave.credits)</td><td>$($wave.killed) / $($wave.spawned)</td><td><meter value='$minimum' max='$maximum'></meter> $minimum / $maximum</td><td>$income</td><td>$balance</td></tr>"
    }
    @"
<section><h2>$($routes[$key]) <span>$outcome</span></h2>
<div><table><thead><tr><th>Волна</th><th>До покупок</th><th>Покупки</th><th>На старте</th><th>Уничтожено</th><th>Мин. HP узла</th><th>Шахта</th><th>После волны</th></tr></thead>
<tbody>$rows</tbody></table></div></section>
"@
}
@"
<!doctype html><html lang="ru"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Рубеж К-7 · Оборона города</title>
<style>
body{margin:auto;max-width:1180px;padding:2vw;background:#091620;color:#edf6ff;font:16px/1.5 system-ui;font-variant-numeric:tabular-nums}
p,small,th{color:#bbcedd}h1{margin-bottom:0}section{margin:28px 0;padding:16px;background:#102633;border:1px solid #264857;border-radius:12px}
h2{font-size:20px;margin-top:0}span{color:#86e5e0;margin-left:12px}div{overflow:auto}table{width:100%;border-collapse:collapse;white-space:nowrap}td,th{text-align:left;padding:9px;border-top:1px solid #264857}th{font-size:14px}ul{list-style:none;margin:0;padding:0}strong{float:right;color:#ffd483;margin-left:10px}meter{display:block;width:104px}
</style><h1>Рубеж К-7 · Оборона города</h1>
<p>Три автоматических забега в Unity. Все начинают с 8 кредитами. Номера в скобках обозначают клетки построек. HP показано до ремонта. В последней колонке уже учтена выплата уцелевшей шахты.</p>
<p>Р-07 выезжает до поворота, отступает вслед за колонной и возвращается к узлу по тревоге. Результат одного забега не показывает шанс победы.</p>
$panels</html>
"@ | Set-Content -Encoding utf8 -LiteralPath "$root/StageTwo.html"
