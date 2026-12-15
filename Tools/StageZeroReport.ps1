# Run after both StageZero tests. All output stays next to the local reports.
$ErrorActionPreference = 'Stop'
$directory = Join-Path $PSScriptRoot '../TestResults/Tempo'
$body = foreach($scenario in @("StageZeroCannon", "StageZeroMine")) {
    $timeline = @(Import-Csv "$directory/$scenario/timeline.csv")
    $events = @(Import-Csv "$directory/$scenario/waves.csv")
    $actions = @(Import-Csv "$directory/$scenario/actions.csv")
    if ($timeline.Count -ne 5 -or $events.Count -ne 5) {throw "Incomplete $scenario"}
    $heading = if ($scenario -eq "StageZeroCannon") {"Пушка"} else {"Шахта"}
    "<article><h2>$heading</h2>"
    $previousEnd = 0.0
    foreach ($t in $timeline) {
        $wave = [int]$t.wave
        $w = $events[$wave-1]
        if ($wave -ne [int]$w.wave -or [math]::Abs([double]$t.start - [double]$t.prep - $previousEnd) -gt .005) {
            throw "$scenario wave $wave has a gap in its timeline"
        }
        $previousEnd = [double]$t.start + [double]$t.end
        $orders = @($actions | Where-Object { [int]$_.wave -eq $wave -and $_.action.StartsWith('buy ') })
        if ($orders.Count -ne [int]$t.purchases) { throw "$scenario wave $wave purchase count differs" }
        $launch = @($actions | Where-Object { [int]$_.wave -eq $wave -and $_.action -eq 'launch' })
        if ($launch.Count -ne 1 -or $launch[0].seconds -ne $t.start -or $launch[0].credits -ne $w.credits) {
            throw "$scenario wave $wave launch differs"
        }
        foreach ($key in 'firstTarget', 'firstShot', 'lastSpawn', 'lastKill', 'end') {
            $column = if ($key -eq 'firstShot') { 'firstHeroShot' } else { $key }
            if ([math]::Abs([double]$t.$key - [double]$w.$column) -gt .006) {
                throw "$scenario wave $wave has inconsistent $key"
            }
        }
        if ([double]$t.firstTarget -lt 0 -or [double]$t.firstShot -lt [double]$t.firstTarget -or
            [double]$t.end -lt [double]$t.lastKill -or
            ($w.phase -ne 'Defeated' -and [double]$t.lastKill -lt [double]$t.lastSpawn)) {
            throw "$scenario wave $wave has inconsistent event order"
        }
        $gate = if([double]$t.entrance -lt 0) {"не дошли"} else {"$($t.entrance) с"}
        $columns = foreach ($key in "moving","fightingStill","noAction","ghost"){
            $pct=([double]$t.$key / [double]$t.end *100).ToString("F3",[cultureinfo]::InvariantCulture)
            "<i class='$key' style='width:$pct%' title='$($t.$key) с'></i>"
        }
        $state = switch ($w.phase) {
            'AllCompleted' { 'Победа' }
            'Defeated' { 'Поражение' }
            default { 'Волна пройдена' }
        }
        $items = foreach ($item in $actions | Where-Object wave -eq $wave) {
            $name = $item.action.Replace("TownHall Zone","Узел").Replace("Mine Zone","Шахта").Replace("Defense Zone","Оборона").Replace("Cannon Turret","Пушка").Replace("Ratusha","").Replace("Mine","").Replace("arrive ","Прибытие · ").Replace("entry","Въезд").Replace("aisle","Центральная полоса").Replace("exit","Выезд").Replace("start","Стартовая позиция").Replace("buy ","Покупка · ").Replace("forecast ","Прогноз · ").Replace(" enemies"," врагов").Replace("launch","Запуск волны").Replace("place trap","Установка ловушки").Replace("trap ","Ловушка ")
            "<tr><td>$($item.seconds)</td><td>$([System.Net.WebUtility]::HtmlEncode($name))</td><td>$($item.credits)</td></tr>"
        }
        @"
<section><h3>Волна $wave <span>$($w.killed) / $($w.spawned) · $($t.end) с</span></h3>
<div class="bar">$columns</div>
<p>Движение $($t.moving) с · Бой стоя $($t.fightingStill) с<br>Без действия $($t.noAction) с · Призрак $($t.ghost) с</p>
<details><summary>События и покупки</summary>
<p>Запуск на $($t.start) с забега. Подготовка $($t.prep) с, в пути $($t.drive) с, ожидание меню $($t.menuWait) с, проверка прогноза $($t.forecast) с.</p>
<p>$state. От старта волны до цели $($t.firstTarget) с, до выстрела $($t.firstShot) с. Въезд · $gate. Последний выход $($t.lastSpawn) с, последняя гибель $($t.lastKill) с. Самая длинная пауза $($t.longestGap) с.</p>
<table><tr><th>Сек.</th><th>Действие</th><th>Кред.</th></tr>$items</table>
</details></section>
"@
    }
    "</article>"
}
@"
<!doctype html><html lang="ru"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>Рубеж К-7 · Этап 0</title>
<style>
*{box-sizing:border-box}body{max-width:1120px;padding:2vw;margin:auto;background:#081621;color:#ecf6fa;font:16px/1.55 system-ui;font-variant-numeric:tabular-nums}h1{margin-bottom:0}h2{color:#86e5e0}h3{margin:0 0 12px}span{float:right;font-weight:400;font-size:15px;color:#c2d2df}main{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,400px),1fr));gap:22px}section{border:1px solid #264857;border-radius:14px;background:#102633;margin-bottom:12px;padding:18px}summary{cursor:pointer;color:#86e5e0}p{color:#c6d6e0;font-size:15px}.bar{height:13px;border-radius:5px;display:flex;overflow:hidden}.moving{background:#49d4c6}.fightingStill{background:#6ea6f2}.noAction{background:#ffbb69}.ghost{background:#d396ef}b{display:inline-block;width:10px;height:10px;border-radius:50%;margin:0 5px 0 12px}table{font-size:14px;width:100%;text-align:left}td,th{border-bottom:1px solid #315263;padding:5px}th:last-child,td:last-child{text-align:right}
</style><header><h1>Рубеж К-7 · Темп первой карты</h1>
<p>Этап 0 · Normal · Два автоматических забега без прокачки. На каждой полосе показаны доли времени боя. Время подготовки указано отдельно. Нажмите на «События и покупки», чтобы увидеть маршрут.</p>
<b class="moving"></b>Движение <b class="fightingStill"></b>Бой стоя <b class="noAction"></b>Без действия <b class="ghost"></b>Призрак
<p>Без действия — Р-07 стоит без цели и зарядки. Это не оценка внимания игрока. Время выбора человеком не измерялось.</p></header>
<main>$body</main></html>
"@ | Set-Content -Encoding utf8 -LiteralPath "$directory/StageZero.html"
