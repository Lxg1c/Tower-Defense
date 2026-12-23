# Gameplay balance review

Базовый Р‑07 наносит до 20 единиц обычного урона в секунду при непрерывной
стрельбе обеих рук. [Таблица оружия, корпусов и 36 навыков](R07-Armory.md)
описывает варианты для сравнительных прогонов и границы расчёта.

Дерево стоит 5 000 постоянных денег. Победа на каждой карте приносит
100 на Normal, 150 на Hard и 225 на Nightmare. Первой победы на Normal
хватает на старт «Арсенала» за 100 или на два разных старта за 50.
За три победы на Normal можно пройти три шага «Арсенала» или четыре
шага «Защиты». Полное дерево без учёта выплат за поражения и покупки
модуля потребует 50 побед на Normal или 23 на уже открытом Nightmare.
Это стоимость разблокировки всех возможностей. Прохождение кампании
по-прежнему не требует полного дерева.

## Проверка кампании и снаряжения

22–23 декабря 2026 года, Windows, Unity 6000.0.72f1. Рабочая копия на основе `d65c549`. Сценарии `*SkillTrial*` сравнивают стандартный корпус, две стандартные пушки и штатный модуль при нуле и 36 навыках. Проверочный профиль покупает полное дерево за 5 000 постоянных денег. Строительный бюджет, цены, враги и выплаты за волны взяты из кампании. Переходы к покупкам ускорены, движение в бою и применение ультимейта автоматизированы. В паре действует одинаковое правило покупок. Сохранение шахты может изменить доступный остаток и последующие улучшения.

В ячейках указаны суммарные секунды боя по игровым часам и число волн без урона по узлу. Подготовка в длительность не входит. У всех строк конечная фаза `AllCompleted`. Одна пара на каждую карту и сложность позволяет проверить возможность победы. Для оценки вероятности победы или длительности партии новичка этих данных мало.

| Карта | Сложность | Без навыков | Все навыки |
|---|---|---:|---:|
| Периметр | Normal | 148,4 с · 4/5 | 143,2 с · 5/5 |
| Периметр | Hard | 347,3 с · 2/5 | 206,2 с · 3/5 |
| Периметр | Nightmare | 253,2 с · 4/5 | 182,5 с · 5/5 |
| Промзона | Normal | 339,2 с · 6/7 | 342,2 с · 6/7 |
| Промзона | Hard | 379,0 с · 6/7 | 343,7 с · 7/7 |
| Промзона | Nightmare | 440,7 с · 5/7 | 361,3 с · 5/7 |
| Центр управления | Normal | 500,2 с · 4/9 | 497,6 с · 4/9 |
| Центр управления | Hard | 548,5 с · 1/9 | 516,5 с · 4/9 |
| Центр управления | Nightmare | 572,8 с · 2/9 | 544,0 с · 2/9 |

На первой карте на Normal и Hard выбрана ранняя казарма с шахтой, на Nightmare — два отряда ближнего боя. На остальных картах отряды охраняют въезды. В центре управления на Nightmare с четвёртой волны отряды отступают к узлу. На первой карте бой без навыков на Hard занял больше времени, чем на Nightmare. На последней волне Hard Р‑07 погиб один раз. Влияние покупок проверили отдельно.

### Одинаковые покупки на Hard и Nightmare

В тестовой копии первой карты провели по три боя без навыков с начальными значениями генератора 712, 713 и 714. На первой волне покупали узел и шахту, на второй — пушку, на третьей — узел II и казарму ближнего боя, на четвёртой — две пушки, на пятой — ещё одну. От ловушек отказались. Сверили по журналам порядок, площадки и покупки до последней достигнутой волны.

| Сценарий | 712 | 713 | 714 |
|---|---|---|---|
| Hard, шахта и один отряд | Победа за 296,1 с | Победа за 347,2 с | Победа за 339,4 с |
| Nightmare, та же застройка | Поражение на пятой волне | Поражение на четвёртой | Поражение на четвёртой |
| Nightmare, две казармы и расходы на пушки | Победа за 257,6 с | Победа за 285,4 с | Победа за 266,8 с |

На Nightmare из-за ограничения покупок к началу последней достигнутой волны оставалось 16, 11 и 11 кредитов соответственно. Эти поражения показывают, что повторять схему Hard без расходования дополнительного бюджета рискованно. Более короткий бой в основной серии на Nightmare сам по себе ничего не говорит о лёгкости этой сложности. Материалы сравнения лежат в `TestResults/Tempo/PairedChecks`. В этом эксперименте тест проверяет корректное завершение боя при любом исходе.

В третьей серии на те же три начальных значения применили `TwoSquads`. Первой покупкой после узла была пушка, со второй волны доступен узел II, с третьей и четвёртой — по казарме ближнего боя. На пятой волне достроили четвёртую пушку и улучшили первую. К началу боя остался один кредит. Минимум здоровья узла в финале составил 1 945, 814 и 1 553 из 2 250. Изменились и первые покупки, и размещение войск, и сумма расходов. Эффект одной только второй казармы здесь не измерен.

### История контрольных прогонов

Таблица собрана из полных прогонов в PlayMode без отрисовки. Шесть боёв первой карты взяты из `FinalTrials.xml`. Во второй части этого запуска при защите промзоны на Normal с 36 навыками на пятой волне выжил один Крушитель. Первый удар по узлу был на 31,9 с, первый приказ на перехват — на 80,3 с, поражение — на 86,9 с. Итог запуска — 17 побед из 18. Сохранены `TestResults/Tempo/BeforeRecall.html` и исходные CSV.

Скорректировали тактику теста для второй и третьей карт. После попадания по узлу при одном оставшемся противнике и паузе в 12 секунд с последнего уничтожения отряд может получить приказ, не дожидаясь 80 с. Ограничения на доступность пути остаются. В повторной серии `RecallFactory.xml` и `RecallControl.xml` завершились победой все 12 боёв. В проблемном бою пятую волну отбили за 55,6 с без приказа. Этот повтор подтверждает возможность победы, но не доказывает пользу именно отзыва. Значения из этих двух серий дополняют таблицу. Итоговые данные и разбор каждой волны лежат в `TestResults/Tempo/FinalSeries` и `R07Campaign.html`.

Первый запуск дал 17 побед из 18 до исправления таймера выстрелов. Промзона на Hard без навыков остановилась в подготовке. Во время ожидания бойцов у узла открывалась карточка улучшения. Тест теперь закрывает её перед стартом, как может сделать игрок. В повторе после правки таймера журнал зафиксировал закрытие `TownHall 1` перед седьмой волной и победу с минимумом 1 760 из 2 250 здоровья узла в этой волне. Обычная блокировка старта при открытом окне сохраняется. Локальные отчёты находятся в `TestResults/Tempo/SkillTrialCampaign.json`, `FactoryHardBefore.json`, `FactoryHardAfter.json`. Таблицы по волнам — `*SkillTrial*/waves.csv` и `*SkillTrial*/combat.csv`.

### Стрельба и корпуса

Два явных теста `CombatTests.ArmoryRange20` и `ArmoryRange60` проводят десятисекундную стрельбу по неподвижным целям с четырёх метров. На каждом шаге симуляции проверены 64 комплекта с двумя вариантами модуля и двумя состояниями дерева. Для каждой руки сравниваются время от первого до последнего выстрела и ожидаемый интервал. Допуск — один кадр и 1 мс на округление. Отдельно проверяется фактическая потеря здоровья с учётом бонусов первого удара и каждого пятого снаряда.

| Шаг симуляции | До правки, комплектов с отклонением | После правки | Два Ротора с Форсажем без навыков, выстрелов за 10 с |
|---|---:|---:|---:|
| 20 кадров/с | 232 из 256 | 0 из 256 | 100 → 111 |
| 60 кадров/с | 224 из 256 | 0 из 256 | 109 → 112 |

Раньше компенсировалась только половина кадра. Теперь таймер сохраняет весь остаток кадра без накопления очереди после долгого перерыва. Разница в один выстрел допустима из-за начала и конца окна наблюдения и задержки правой руки. Во всех 512 случаях урон соответствовал выпущенным снарядам. Это проверка темпа и урона на стенде. Она не устанавливает лучший комплект для движущихся целей, укрытий и боя на нескольких направлениях.

У «Эгиды» 95 здоровья и 35 щита. Она быстрее штурмового корпуса, который раньше имел только 120 здоровья. Чтобы сохранить преимущество тяжёлой брони при непрерывной атаке, у штурмового теперь 140 здоровья. В тесте без навыков он выдержал удар на 130, а «Эгида» ушла на восстановление. При двух попаданиях на 65 и 100 с паузой 6,2 с выжила только «Эгида». Проверка — `ArmoryAssaultSurvivesBurstButAegisRecoversFasterBetweenAttacks`.

### Темп постоянного развития

За победу на каждой из трёх сложностей всех карт игрок получит 1 425. За эти деньги можно пройти любую из четырёх веток целиком и купить «Форсаж». После покупки ветки «Арсенал» и модуля останется 50, на других путях — 150. Проверка — `CampaignFundsAFullPathAndOverdriveWithoutRepeatingAWin`. Цены и выплаты сохранены. Для оценки дальнейшего интереса нужен [плейтест](Replay-Study.md#протокол-наблюдения).

### Как повторить проверку

В Unity Test Runner запустить явные тесты PlayMode с подстрокой `SkillTrial` из `LevelTempoTests`. Для каждой комбинации имя заканчивается на `Base` или `Full`. Использовать свежий каталог замеров для каждой серии. Убедиться, что отчёт Test Runner содержит все 18 результатов, и сверить конечную фазу в CSV. Для сравнения по волнам выполнить из корня проекта

```powershell
python Tools/R07CampaignReport.py
```

[Скрипт](../Tools/R07CampaignReport.py) читает `TestResults/Tempo` и создаёт в нём локальный `R07Campaign.html`. Параметры `--root`, `--out` и `--label` позволяют разделить серии. Неполная запись, пропуск волны или расхождение числа противников и уничтоженных целей в отбитой волне останавливают экспорт. Поражение показывается отдельным результатом. Откройте блок «Посмотреть волны», чтобы сверить число противников, минимум здоровья узла и время первого попадания.

Проверки стрельбы запускаются отдельно по фильтру `ArmoryRange`. Две таблицы `R07Range20.csv` и `R07Range60.csv` в той же папке содержат по 256 наблюдений. Для каждой руки `Drift` показывает разницу между измеренным и расчётным временем от первого до последнего выстрела в секундах.

## Набор построек по картам

Сверка 15 декабря 2026 года по разделу 3 [GDD](GDD.md), настройкам 16 точек общей сцены Level и ценам в TowerLoadout. Старые записи D-41 и D-47 относили стену ко второй карте. В тексте раздела 3 ворота уже открываются на первой. У последующих локаций пока общая сцена. Ниже отдельно указано, что доступно в прототипе и как задумана кампания.

| Карта | В основной игре с 19 декабря | В плане знакомства с постройками |
|---|---|---|
| 1. Город | Узел, шахты, пушки, импульсные башни, ворота, обе казармы и мортира | Узел, шахты, пушки, импульсные башни и ворота |
| 2. Промышленная зона | Узел, 6 шахт, 10 точек для пушек и импульсных башен, двое ворот и 2 ближние казармы | К набору города добавляется ближняя казарма |
| 3. Центр управления | Узел, 6 шахт, 12 точек для пушек и импульсных башен, трое ворот, 3 казармы с выбором отряда и 3 позиции мортиры | Добавляются дальняя казарма и мортира |

В городе узел стоит 5. На первом уровне узла доступны две пушки по 3 и две шахты по 2. После улучшения узла за 5 открываются ещё две шахты, две точки с выбором пушки или импульсной башни за 5, ворота за 3 и точка ближней казармы за 5. После следующего улучшения за 7 добавляются две шахты, две позиции мортиры по 9, вторая площадка казармы и вариант дальнего отряда за 5. Ограничения конкретной площадки и самой карточки применяются вместе.

В демо сохранён полный набор города. Ближняя казарма участвовала в победных забегах на всех трёх сложностях. Для кампании порядок открытия построек из раздела 3 GDD остаётся отдельной задачей.

## Бюджет кампании на 19 декабря

Обе локации стартуют с 10 кредитами. В таблице приведены выплаты за уже пройденные волны до финального боя. В общую сумму входит стартовый кошелёк. Доход шахт увеличивает доступную сумму. Победа по-прежнему даёт 100, 150 или 225 постоянных денег в зависимости от сложности.

| Карта | Сложность | Кредиты после каждой волны до финала | Всего до финала |
|---|---|---|---:|
| Промзона | Normal | 9, 10, 8, 8, 9, 10 | 64 |
| Промзона | Hard | 13, 12, 9, 9, 10, 10 | 73 |
| Промзона | Nightmare | 16, 15, 12, 12, 12, 12 | 89 |
| Центр | Normal | 9, 13, 17, 13, 10, 10, 10, 10 | 102 |
| Центр | Hard | 13, 19, 15, 12, 12, 12, 12, 12 | 117 |
| Центр | Nightmare | 16, 19, 15, 14, 14, 14, 14, 14 | 130 |

На повышенных сложностях больше кредитов требуется раньше, поскольку первый фланг оказывается под повторным ударом одновременно с открытием нового направления. На Nightmare в промзоне изменён интервал финальной волны. В центре скорректированы интервалы на волнах 1, 4 и 5 обеих повышенных сложностей, а также 2 и 9 на Nightmare. Число врагов, их здоровье, урон и скорость сохранены. [Разбор прохождений](Campaign-Layout-Plan.md#бюджет-и-приёмка).

## Бюджет города на 16 декабря

Старт на всех сложностях даёт 8 кредитов. За пять волн на Normal и Hard выплачивается 4 / 8 / 4 / 4 / 4, на Nightmare — 8 / 8 / 12 / 8 / 4. Без шахты до финального боя на Nightmare доступно 44 кредита вместо 28. Награда за последнюю волну в этот бюджет не входит. Постоянные награды за победу остались 100 / 150 / 225.

| Перед волной Nightmare | Доступно | Покупки | Остаток |
|---|---:|---|---:|
| 1 | 8 | Узел за 5 и пушка за 3 | 0 |
| 2 | 8 | Вторая пушка за 3 и узел II за 5 | 0 |
| 3 | 8 | Тыловая пушка за 3 и ближняя казарма за 5 | 0 |
| 4 | 12 | Узел III за 7 и вторая ближняя казарма за 5 | 0 |
| 5 | 8 | Четвёртая пушка за 3 и улучшение первой за 4 | 1 |

Это один [проверенный вариант обороны](Tempo-Baseline.md#казармы-и-бюджет-nightmare). Для сравнения с воротами и потери дохода шахты см. [первые забеги](Tempo-Baseline.md#оборона-на-hard-и-nightmare).

## Контрольные бои 20 декабря

В городе на Normal ранняя ближняя казарма помогла пройти пять волн без навыков. На Hard с тем же порядком строительства без улучшений Р‑07 на пятой волне уничтожил 27 из 67 противников, узел был потерян. После покупки здоровья за 100 денег первой победы на Normal герой начал со 115 HP. В этом прогоне база выжила, минимум составил 252 из 1950 HP. При более поздней покупке казармы с тем же навыком осталось минимум 196 HP. На Nightmare план с двумя отрядами прошёл без навыков, минимум составил 1830 из 2250 HP. Это результаты отдельных боёв. Вклад навыка и разброс боёв требуют большего числа повторов.

На Hard для ранней казармы покупали узел и шахту, перед второй волной — пушку, перед третьей — узел II и казарму. В четвёртой и пятой волнах добавили ещё три пушки. Если покупать вторую пушку одновременно с улучшением узла перед второй волной, как на Nightmare, четырёх кредитов за первую волну недостаточно. Локальный отчёт — `TestResults/Finish1220/CityHard.xml`. Фактический результат боя записан в `waves.csv` в столбце `phase`. Успешная запись таблицы возможна и при поражении.

В [сравнении на двух новых картах](Campaign-Layout-Plan.md#проверка-флангов-20-декабря) оборона флангов сохранила две дополнительные выплаты в промзоне и три в центре управления. Положение шахт в центре изменено, все шесть остались внутри двора. Выплаты и цены сохранены.

## Первый уровень · усиленные волны

15 декабря 2026 года после [сравнения темпа](Tempo-Baseline.md#отклик-на-первых-двух-волнах)
боевая скорость Р-07 в общей сцене Level выросла с 5,75 до 7 м/с.
В подготовке осталось 8,625 м/с, в состоянии призрака 5,75 м/с.
На первой карте на Normal множитель марша наземных врагов до контакта
составляет ×2 в первой волне и ×1,65 в последующих. На последнем отрезке
пути, при переключении на героя или получении урона действует обычная
боевая скорость. У летунов, а также на Hard и Nightmare марш не менялся.

| Волна | Изменение на Normal | Врагов N / H / NM | Суммарное HP N / H / NM |
| --- | --- | ---: | ---: |
| 1 | 6 пауков | 6 / 6 / 6 | 180 / 270 / 360 |
| 2 | 13 пауков и 3 летуна | 16 / 17 / 18 | 465 / 742,5 / 1 050 |
| 3 | 25 пауков, 6 летунов и 5 стрелков | 36 / 37 / 38 | 1 000 / 1 545 / 2 120 |
| 4 | 32 паука, 6 летунов, 6 стрелков и 1 Крушитель | 45 / 46 / 47 | 1 590 / 2 430 / 3 300 |
| 5 | 48 пауков, 7 летунов, 9 стрелков и 2 Крушителя | 66 / 67 / 68 | 2 515 / 3 817,5 / 5 150 |

13 декабря интервал появления врагов в пятой волне Normal на первой карте
изменён с 0,25 до 0,35 с. Это интервал четвёртой волны. В финале выходит 66 врагов,
включая двух Крушителей. Состав и награды сохранены. Измерения приведены
в [сравнении темпа финала](Tempo-Baseline.md#интервал-выхода-на-пятой-волне).

После корректировки двора [шесть контрольных забегов](Tempo-Baseline.md#контрольные-забеги-после-сдвига-построек)
без постоянных навыков дали две победы на Normal. На Hard обе попытки
закончились на пятой волне, на Nightmare — на второй и четвёртой. В отдельном
повторе с шахтой на Nightmare возврат по тревоге помог пройти вторую волну.
Для решения об изменении сложности нужен плейтест с доступными навыками.

На повышенных сложностях со второй волны добавляется один паук на Hard
или два на Nightmare. Для обеих сложностей в финале оставлен интервал 0,25 с.
Множители характеристик, цены и награды сохранены. Дополнительная задержка
в четвёртой и пятой волнах вызвана временем
на выход Крушителей. Суммарное HP на Normal выросло на 23% в четвёртой
волне и на 12% в пятой. В четвёртой волне игрок впервые сталкивается с
Крушителем вместе со стрелками. Проходимость новых волн человеком без
постоянной прокачки предстоит проверить.

## Первый уровень · до усиления волн

Базовая скорость наземных врагов на Normal — 3,60 м/с у Паука, 3,45 у
Крушителя и 3,40 у Стрелка. Разброс между быстрым и медленным уменьшился
с 1,49 до 0,20 м/с. Так тяжёлый враг меньше растягивает группу, а Стрелок
отличается дальностью и порядком выхода. Крушитель выходит первым.
Минимальная пауза за ним составляет 0,7 с. Состав волн и параметры полёта
летунов сохранены.

| Волна | Врагов N / H / NM | Суммарное HP N / H / NM | Выход первого–последнего на Normal, с | HP за секунду спавна на Normal |
| --- | ---: | ---: | ---: | ---: |
| 1 | 6 / 6 / 6 | 180 / 270 / 360 | 3,25 | 55 |
| 2 | 14 / 15 / 16 | 410 / 660 / 940 | 7,15 | 57 |
| 3 | 28 / 29 / 30 | 815 / 1 267,5 / 1 750 | 12,15 | 67 |
| 4 | 45 / 46 / 47 | 1 295 / 1 987,5 / 2 710 | 15,40 | 84 |
| 5 | 66 / 67 / 68 | 2 240 / 3 405 / 4 600 | 16,70 | 134 |

Данные взяты из `Level1.asset` и префабов врагов. Формула здоровья для строки
волны в таблице с четырьмя счётчиками типов в `B2:E2`, множителем сложности в
`F2` и базовым HP тех же типов в `B20:E20` выглядит так
`=SUMPRODUCT(B2:E2,$B$20:$E$20)*F2`. Время выхода считается по паузам
между появлениями с учётом отдельной паузы за Крушителем. HP за секунду
спавна — отношение этих двух величин. Это оценка плотности выхода из
коллектора. Фактический натиск у ворот зависит от пути, построек и действий игрока.

На Normal от четвёртой к пятой волне плотность выхода вырастает примерно
на 60%. Крушитель несёт 360 HP, около 16% здоровья всей пятой волны.
Ворота первого уровня имеют 180 HP. Паук наносит 6 урона за один удар в
секунду. Три Паука дают 18 урона/с. Время под непрерывной атакой сокращается
с примерно 30 до 10 секунд ещё до участия Крушителя. Урон и здоровье в
этом изменении сохранены. Сначала измеряем эффект того, что враги
действительно могут атаковать одновременно.

Для контрольного сравнения используем пятые волны Normal и Hard без постоянных
навыков. Для каждой сложности повторяем один и тот же порядок действий с
пушкой и с пушкой плюс Пульс-башней. Записываем время от первого спавна до
первого удара по воротам, число врагов у ворот, время пролома, оставшееся HP
узла и пик живых врагов. Так можно отличить слишком плотный спавн от слабой
обороны и проверить собственную роль Пульс-башни в толпе. После
воспроизводимых прогонов проверяем обе расстановки с игроками и спрашиваем,
где им пришлось менять план. Количества в таблице — расчёт, а эти замеры
снимаются в игре.

Контроль навигации в Unity подтвердил выход всех 66 врагов пятой волны Normal.
В радиусе 8 м от узла одновременно оказалось не менее восьми наземных врагов
при выключенной стрельбе героя и увеличенном здоровье узла. Отдельная проверка
зафиксировала удары трёх Пауков по одним закрытым воротам.

Источники подхода — [Game Balance, Ian Schreiber и Brenda Romero](https://www.routledge.com/Game-Balance/Schreiber-Romero/p/book/9781498799577)
и [разбор темпа волн Valve](https://store.steampowered.com/news/posts/?enddate=1637079079&feed=steam_community_announcements).

## Historical Level 1 proposal — 8 November 2026

The unupgraded R-07 fires two staggered projectiles per volley. Each projectile
deals 5 damage, so a full volley deals 10 when both hit. Base enemy HP is Spider
30, Shooter 20, Bat 25 and Destroyer 360. Normal therefore needs 3/2/3/36 full
volleys; Hard uses 1.5x HP, so Spider needs 5, Shooter 3 and Bat 4 full volleys.
Nightmare uses 2x HP.
Enemy attack damage remains unchanged. Hard/Nightmare movement speed is 1.08x/1.16x;
temporary slows preserve those base speeds when they expire. Permanent player
damage skills and other damage sources change the actual number of hits.

| Wave | Normal | Hard | Nightmare |
| --- | ---: | ---: | ---: |
| 1 | 6 | 6 | 6 |
| 2 | 14 | 15 | 16 |
| 3 | 28 | 29 | 30 |
| 4 | 45 | 46 | 47 |
| 5 | 66 | 67 | 68 |

The Normal finale contains 55 Spider, 6 Bat, 4 Shooter and 1 Destroyer.
Spawn intervals are 0.65/0.55/0.45/0.35/0.25 seconds from wave 1 to wave 5
on all three difficulties. The final wave now spawns its 66 Normal enemies in
roughly 16.5 seconds of game time instead of 26.4 seconds. An Editor autopilot
run after this change completed all five Normal waves without permanent skills;
the fifth wave reached 51 enemies alive at once, up from 36 in the previous run.
These counts target a crowded fight like the reference; they are not yet a
measured performance or human balance result. Level 1 points now unlock in
part through construction: the second mine follows the first, and Pulse points
follow the cannon and then earlier Pulse points, alongside town-hall levels.
Wave 2 pays 8 build coins instead of 4, so the player can choose the town-hall
upgrade and first Pulse before wave 3 after either opening. Later wave rewards
remain 4 coins. This economy still needs a live-player balance check.

An Editor-only moving-hero autopilot with no permanent skills completed all five
Normal waves after opening with a mine. The fifth wave reached 36 enemies alive
at once. The same simple route on Hard reached wave 5 but lost; a cannon-first
route before the wave-2 reward adjustment lost in wave 3. These runs verify that
the wave and building systems execute, not that a human can or cannot win Hard.

## Previous November 2026 first-location pass

The sections below preserve earlier measurements and configurations as history.
The earlier `Level1.asset` had five waves per difficulty and 8 starting coins.
After the 5-coin town hall, the player can choose an early 2-coin mine or a
3-coin cannon. Automated moving-hero runs completed all five Normal waves
with either opening, without permanent skills or enemy/base-health cheats.
One spawn point is used by every Level 1 wave. The first location offers only
the mine and cannon initially; three new defense points offer Pulse after town
hall level 2. Later-location points remain available on Levels 2 and 3 because
all three levels share one scene.

| Wave | Normal composition |
| --- | --- |
| 1 | 5 Spider |
| 2 | 9 Spider, 2 Bat |
| 3 | 11 Spider, 3 Bat |
| 4 | 13 Spider, 3 Bat, 2 Shooter |
| 5 | 15 Spider, 4 Bat, 3 Shooter, 1 Destroyer |

| Wave | Hard composition | Nightmare composition |
| --- | --- | --- |
| 1 | 6 Spider | 7 Spider |
| 2 | 9 Spider, 2 Bat | 9 Spider, 2 Bat, 1 Shooter |
| 3 | 11 Spider, 3 Bat, 1 Shooter | 12 Spider, 3 Bat, 1 Shooter, 1 Destroyer |
| 4 | 13 Spider, 3 Bat, 2 Shooter, 1 Destroyer | 14 Spider, 3 Bat, 2 Shooter, 1 Destroyer |
| 5 | 16 Spider, 4 Bat, 3 Shooter, 1 Destroyer | 17 Spider, 4 Bat, 4 Shooter, 2 Destroyer |

All three difficulties use 1.05-second spawn intervals and 1.0 health/damage
multipliers. Difficulty now comes from composition and modest count increases:
Shooter appears earlier on Hard and Nightmare, and Destroyer appears earlier on
those difficulties. These are four existing enemy types, not newly created models.
Bat base HP was reduced from 120 to 70 on every difficulty; it is now more
fragile than Spider (90 HP). The earlier uniform +25% stat-scaling hypothesis
was retired after the author's feedback that it made familiar enemies too tough.
Because Bat is shared by all levels, Level 3 Normal wave 3 was reduced from
17 to 16 Spider to keep its existing inter-wave HP growth guardrail passing.

Automated five-wave runs with a moving, shooting R-07 and purchased buildings
cleared Normal with both mine-first and cannon-first openings before this pass.
With the new composition and no permanent skills, Hard and Nightmare mine-first
both cleared all five waves; Hard cannon-first also cleared, including a run
without using the ultimate. The victory panels showed 150 and 225 permanent
money on Hard and Nightmare. This proves the revised configurations can be
completed by this automated policy, but it does not establish human win rates
or the intended difference in effort. Human playtests must check that Hard and
Nightmare remain meaningfully harder and that Bat survives long enough to play
its mine-hunting role.

An earlier idle-hero smoke showed cannon surviving wave 1 and mine losing,
which makes active hero play matter. Bat prioritizes surviving mines before
the base; Destroyer rushes the base. Pulse damage and slow apply to ground
enemies, with a PlayMode check for 40 simultaneous colliders. The unchanged
Level 1 NavMesh has a complete five-corner path from spawn to town hall; no
rebake was needed after these data-only edits.

Baseline inspected and the first corrective pass implemented on 2026-09-20.
The initial measurements below are retained for comparison. These changes are
starting balance targets, not proof of final difficulty or player win rates.

## Implemented corrections

- Hero and cannon detection uses a horizontal circle with a separate vertical
  limit of 12 units above/below the shooter. The radius remains 10 before upgrades,
  matching the ground range indicator. Target aim points must lie inside the
  cylinder; box-query corner hits are excluded. Target layers and line of sight
  still apply. Closest-target selection uses horizontal distance and rejects dead
  or out-of-range cached targets.
- Both mine upgrades now cost **1 coin** and retain their existing income and
  health multipliers. Each adds 1 coin per surviving wave, so incremental income
  repays the upgrade after one clear. Base unlocks and one-action-per-phase rules
  remain in force. An upgrade immediately before the final wave is a health
  investment, not a source of spendable profit in this campaign.
- Wave composition now grows within an introductory HP budget of at most 60%
  per wave. This budget is a configuration guardrail, not a difficulty formula.
  Wave 2 introduces only two bats; the finale combines the established threats.

| Wave | Current composition | Total starting enemy HP |
| --- | --- | ---: |
| 1 | 10 spiders | 750 |
| 2 | 10 spiders, 2 bats | 950 |
| 3 | 10 spiders, 1 destroyer, 3 shooters, 2 bats | 1,475 |
| 4 | 12 spiders, 3 bats, 4 shooters, 2 destroyers | 2,100 |

Enemy health/damage, hero damage, starting funds, wave rewards and spawn intervals
are unchanged. The first base upgrade still competes with immediate construction.

## Original economy findings

The player starts with 10 coins. The base costs 5, a cannon 3, a pulse tower 5,
a mine 2 and barracks 5. Each wave rewards 4 coins; enemies currently reward none.
A surviving mine adds 1 coin per wave.

Base + cannon + mine spends all starting money. Clearing wave 1 with that mine
leaves 5 coins, exactly the first base upgrade's price. That upgrade opens more
building capacity and upgrades but leaves no money to use it immediately. This
is a real tradeoff to test against saving or building another mine, not proof
that upgrading the base is the right opening.

Mine upgrades originally cost 75 and 150. Each added only 1 coin to income per surviving wave.
Their income-only payback periods are therefore 75 and 150 waves, far beyond
this four-wave level. Extra health has value, but these prices are out of scale
with both income and other purchases.

For this short level, an upgrade available before wave 3 must recover its cost
before wave 4; income awarded after victory does not help win the run. This led
to the one-clear payback target above. Comparing it with another mine and combat
power remains part of human playtesting.

## Original wave progression

| Wave | Composition | Total starting enemy HP |
| --- | --- | ---: |
| 1 | 10 spiders | 750 |
| 2 | 15 spiders, 5 bats | 1,625 |
| 3 | 10 spiders, 2 destroyers, 3 shooters, 4 bats | 1,975 |
| 4 | 12 spiders, 5 bats, 6 shooters | 1,850 |

Entries spawn sequentially at one-second intervals, with random spawn points.
HP alone does not measure difficulty: range, flight, approach routes and overlap
between groups also matter. Wave 2 more than doubles total HP while introducing
flight. Wave 3 introduces two more enemy types. Wave 4 has more shooters but no
destroyers, so it is not automatically the hardest wave.

Suggested teaching sequence: establish basic combat, introduce flight with a
small readable group, introduce armored/ranged pressure, then combine known
threats for the finale. Validate changes one wave at a time.

## Instrumented baseline results

Both runs used normal purchase validation, costs, health and combat, at normal
time scale. Automation selected purchases without walking to the zones. It bought
base + cannon + mine, then the first base upgrade after wave 1. Random seed 101
was used, but frame timing means these runs are not deterministic simulations.

| Policy | Wave 1 duration | Wave 1 minimum base HP | Result |
| --- | ---: | ---: | --- |
| Stationary hero near the front, no ultimate | 23.1 s | 1,500 / 1,500 | Defeat in wave 2; one hero death |
| Stationary hero nearer the base, automatic full-charge ultimate when targeting | 24.5 s | 1,500 / 1,500 | Defeat in wave 2; one hero death |

The second run ended with five full-health bats attacking the base and no hero
target. The bats were on the correct enemy layer, but none entered the hero's
detection sphere at that position. Their collider centers were approximately
10–11.5 world units high, while the hero root was about 2 units high. Detection
uses a 3D sphere with radius 10, so aerial height consumes horizontal coverage.
This observation does not establish that a moving hero cannot counter them.

These are limited stationary-policy probes, not completed human playthroughs.
Waves 3 and 4 were not reached. Changing hero position and ultimate use together
also prevents attributing the difference to either factor individually.
Local raw traces are in ignored `Temp/balance-baseline.txt` and
`Temp/balance-guard.txt`; the durable results are recorded above.

## Follow-up playtesting

### Post-change stationary integration run

The same base-guard automation and seed 101 now produced:

| Wave | Outcome | Clear duration | Minimum base HP | Hero deaths in wave |
| --- | --- | ---: | ---: | ---: |
| 1 | Cleared | 22.2 s | 1,500 / 1,500 | 0 |
| 2 | Cleared | 37.9 s | 1,625 / 1,950 | 1 |
| 3 | Cleared | 60.4 s | 1,635 / 1,950 | 1 |
| 4 | Defeat, two enemies remaining | — | 0 / 1,950 | 2 |

The opening stayed base + cannon + mine. After wave 1 it bought the base upgrade;
after wave 2, a second cannon and the 1-coin mine upgrade; after wave 3, the first
cannon upgrade. The mine did not survive waves 2 or 3, and correctly paid no
income. A cheap upgrade still requires protecting the investment.

The run confirms progression past the old wave-2 failure and exercises the full
wave sequence, but does not prove victory is achievable with every strategy or
establish a human win rate. Multiple changes were applied together, so their
individual effects cannot be isolated from this run. The raw trace is in ignored
`Temp/balance-after.txt`. Play Mode was stopped after defeat.

### Remaining comparisons

1. Play wave 2 with active movement. Check whether the revised aerial coverage
   feels fair and whether players understand where to stand.
2. Compare the same opening with and without the early base upgrade, then a
   combat-heavy opening. Record minimum base health, hero deaths, purchases,
   unspent coins and wave duration. Use several spawn seeds for each policy.
3. Compare the revised mine upgrades with combat spending. Verify that economy
   investment is useful without becoming mandatory.
4. Complete waves 3 and 4 with those policies. Tune enemy counts/composition only
   after identifying the cause of losses. Change one variable at a time.

The intended result is several viable spending choices, an understandable first
encounter with each enemy type and a finale that tests previous lessons. Exact
win-rate or duration targets still need a design decision and human playtests.

## Regression coverage

`BalanceConfigurationTests` checks the actual mine prefab's marginal-income
payback and the Level scene's wave growth, small flight introduction and armored
finale. It opens a preview scene and closes it without saving. Existing Edit Mode
tests cover purchase rejection, unlocks and reward accounting.

Play Mode `CombatTests` reproduces the previously missed elevated target and
requires actual projectile damage. It checks cylindrical range/height boundaries,
layer filtering, duplicate colliders, dead targets, range upgrades, and mine
income after survival, destruction/repair and repeated component rebinding.

Verification: the new economy, wave-budget and elevated-target tests failed
against the original configuration/behavior. After the changes, **31/31 Edit Mode**
and **15/15 Play Mode** tests passed in Unity 6000.0.72f1. These are Editor runs;
a standalone Player build was not part of this pass.

Capture minimum base HP during combat: end-of-wave repairs would hide damage in
an end-of-wave-only measurement. Automated tests can protect mechanics; they
cannot establish whether the game feels fair or fun.

## September 2026 difficulty pass

The earlier measurements above describe the previous balance. The new pass raises
enemy health to 90/120/90/360 and attack damage to 6/12/7/35.
Level 1 begins with 8 spiders and ends with 13 spiders plus 3 shooters. Levels 2
and 3 introduce bats and destroyers sooner and contain more enemies. Spawn
intervals are 1.05 seconds in Level 1 and 0.85 seconds in Levels 2–3. The
`LevelDefinition` assets remain the developer's place to tune each wave.

Normal bullet prefabs now fly at 32 units/second and the ultimate at 30, with an
eight-second cooldown after a short charge that reaches ten seconds after a full charge.
Spider pickups currently have a 25% drop chance and grant 12 seconds of
slowing shots; each hit halves enemy movement speed for 2.5 seconds. The player
can accumulate up to 24 seconds of bonus time.
Automated tests cover cooldown and high-speed
projectile hits. Human playtests are still needed to judge whether the increased
enemy pressure feels fair.
