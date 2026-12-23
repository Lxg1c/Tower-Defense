"""Summarize SkillTrial PlayMode reports. Run from any directory with Python 3."""
import argparse
import csv
from html import escape
from pathlib import Path

TEMPO = Path(__file__).resolve().parents[1] / "TestResults" / "Tempo"
LEVELS = [
    ("StageTwoBudget", "Внешний периметр", 5),
    ("CampaignFactory", "Промышленная зона", 7),
    ("CampaignControl", "Центр управления", 9),
]
DIFFICULTIES = ("Normal", "Hard", "Nightmare")


def read_trial(root, prefix, difficulty, skills, count):
    city = prefix == "StageTwoBudget"
    trial = f"{prefix}SkillTrial{difficulty}{skills}"
    path = root / trial / ("waves.csv" if city else "combat.csv")
    with path.open(encoding="utf-8-sig", newline="") as stream:
        waves = list(csv.DictReader(stream))
    outcome = "phase" if city else "outcome"
    if not waves or len(waves) > count or waves[-1][outcome] not in ("Defeated", "AllCompleted"):
        raise ValueError(f"{path}: missing terminal wave")
    win = waves[-1][outcome] == "AllCompleted"
    if win and len(waves) != count:
        raise ValueError(f"{path}: expected {count} waves")
    result = []
    for index, row in enumerate(waves, 1):
        dead = row[outcome] == "Defeated"
        if int(row["wave"]) != index or (index < len(waves) and row[outcome] != "Build"):
            raise ValueError(f"{path}: unexpected sequence at wave {index}")
        kills = int(row["killed" if city else "kills"])
        enemies = int(row["spawned" if city else "enemies"])
        if not dead and kills != enemies:
            raise ValueError(f"{path}: unfinished combat at wave {index}")
        first = float(row["firstCoreHit"])
        hp = round(float(row["coreMinHP" if city else "minimumHP"]))
        maximum = round(float(row["coreMaxHP" if city else "maxHP"]))
        seconds = float(row["end" if city else "seconds"])
        if maximum <= 0 or not 0 <= hp <= maximum or seconds <= 0:
            raise ValueError(f"{path}: invalid health or duration at wave {index}")
        result.append((seconds, kills, enemies, hp, maximum, first))
    return win, result


def seconds_text(value):
    minutes, seconds = divmod(round(value), 60)
    return f"{minutes}:{seconds:02d}"


def render_trial(title, win, waves):
    rows, marks = [], []
    for n, (seconds, kills, enemies, hp, maximum, first) in enumerate(waves, 1):
        hit = first >= 0
        marker = "×" if hit else str(n)
        desc = f"Удар на {first:.1f} с" if hit else "Без урона"
        style = ' class="hit"' if hit else ""
        marks.append(f'<span{style} title="Волна {n} · {desc}">{marker}</span>')
        rows.append(f"<tr><td>{n}</td><td>{seconds_text(seconds)}</td><td>{kills} / {enemies}</td>"
                    f"<td>{hp} / {maximum}</td><td>{desc}</td></tr>")
    duration = seconds_text(sum(wave[0] for wave in waves))
    outcome = "Победа" if win else "Поражение"
    clean = sum(wave[-1] < 0 for wave in waves)
    score = f"{clean}/{len(waves)}" if win else "—"
    return f"""<article><h3>{title}</h3>
    <p>{outcome} · {duration} боя</p>
    <div class="score"><strong>{score}</strong> {''.join(marks)}</div>
    <details><summary>Посмотреть волны</summary>
    <div class="scroll"><table><thead><tr><th>Волна</th><th>Время</th><th>Убито</th>
    <th>Мин. HP узла</th><th>Первый удар</th></tr></thead>
    <tbody>{''.join(rows)}</tbody></table></div></details></article>"""


PAGE = """<!doctype html><html lang="ru"><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>Рубеж К-7 · Проверка кампании</title>
<style>
*{box-sizing:border-box}body{margin:0 auto;max-width:1220px;padding:4vw 3vw;background:#091b27;color:#edfaff;font:16px/1.45 system-ui,sans-serif}
header{border-left:5px solid #ffda73;padding-left:18px}h1,h2,h3,p{margin:0 0 .4em}h1{font-size:clamp(23px,3vw,40px)}
h2{font-size:19px;margin-top:1.6em}h3,summary{color:#8cefe4}p{color:#bbd3df}
section{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:16px}
article{min-width:0;background:#112c3d;border:1px solid #2c5365;border-radius:14px;padding:18px}
.score{display:flex;align-items:center;gap:4px;margin:12px 0;font-weight:650;font-variant-numeric:tabular-nums}
strong{color:#ffda73;margin-right:6px}span{background:#1d524f;color:#94fff3;width:27px;border-radius:4px;text-align:center}
.hit{background:#673941;color:#ffb5a2}details{font-size:14px}summary{cursor:pointer;padding:7px 0}
.scroll{overflow:auto}table{width:100%%;border-collapse:collapse;white-space:nowrap;font-variant-numeric:tabular-nums}
td,th{padding:7px 5px;text-align:right;border-top:1px solid #315364}th{font-weight:550;color:#bdd8e0}
td:first-child,th:first-child{text-align:left}
@media(max-width:940px){section{grid-template-columns:1fr;gap:9px}article{padding:13px}}
</style><header><p>РУБЕЖ К-7 &nbsp; / &nbsp; Р-07</p><h1>Проверка кампании</h1>
<p>Название серии · %s</p><p>Победы · %d из 18 &nbsp; · &nbsp; Стандартные пушки, корпус и модуль</p></header>
<p style="margin-top:20px">Цифра означает волну без урона по узлу, крестик отмечает прорыв.
Время указано в минутах и секундах по игровым часам, без подготовки.
На каждую комбинацию приходится один автоматический забег.</p>%s</html>"""


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, default=TEMPO)
    parser.add_argument("--out", type=Path, default=TEMPO / "R07Campaign.html")
    parser.add_argument("--label", default="SkillTrial")
    args = parser.parse_args()
    blocks = []
    won = 0
    for prefix, title, count in LEVELS:
        for difficulty in DIFFICULTIES:
            blocks.append(f"<h2>{title} · {difficulty}</h2><section>")
            for key, name in (("Base", "Без навыков"), ("Full", "36 навыков")):
                win, waves = read_trial(args.root, prefix, difficulty, key, count)
                blocks.append(render_trial(name, win, waves))
                won += win
            blocks.append("</section>")
    args.out.write_text(PAGE % (escape(args.label), won, "".join(blocks)), encoding="utf-8")
    print(f"{won}/18 wins, {args.out}")


if __name__ == "__main__":
    main()
