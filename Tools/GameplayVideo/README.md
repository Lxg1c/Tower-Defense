# Запись геймплея

Откройте Game View в Unity, выберите нужное разрешение и запустите Play Mode.
Команда снимает итоговый кадр вместе с HUD и сохраняет стереозвук Unity.
Во время записи оставьте Game View открытым в том же размере.

```powershell
unity command run_script --file Tools/GameplayVideo/Record.cs --entry GameplayVideo.Start --args '["Logs/Gameplay/Take01",12,30]'
```

Аргументы задают новую папку, длительность в секундах и FPS. Когда появится
`capture.txt`, проверьте число кадров. Собрать видеодорожку и звук можно
одной командой FFmpeg.

```powershell
ffmpeg -framerate 30 -i Logs/Gameplay/Take01/frame-%05d.jpg -i Logs/Gameplay/Take01/audio.wav -c:v libx264 -pix_fmt yuv420p -c:a aac -movflags +faststart Logs/Gameplay/Take01.mp4
```

Если нужен повторяемый дубль, добавьте к скрипту вторую часть класса
`GameplayVideo` с реализацией `DirectFrame(int frame, int fps)`.
Сценарий вызывается перед захватом каждого кадра. Звук и видео записываются
с фиксированным игровым шагом. Такой дубль подходит для монтажа. Для замеров
FPS используйте обычный игровой запуск.

## Монтаж

В JSON-плане задайте список фрагментов с длительностью и файлами. Пути считаются
от папки плана. Если у фрагмента есть поле `with`, кадры идут рядом, а звук
берётся из правого видео. При `silent: true` на этом фрагменте будет тишина.

```json
[
  {
    "seconds": 5,
    "main": { "video": "Earlier.mp4", "start": 10, "label": "До" },
    "with": { "video": "Current.mp4", "start": 4, "label": "После" },
    "title": "Как оживает база",
    "detail": "После покупки узла включается питание."
  }
]
```

```powershell
python Tools/GameplayVideo/assemble.py Logs/Gameplay/plan.json Logs/Gameplay/Comparison.mp4 --ffmpeg ffmpeg
```

Для монтажа нужны FFmpeg с libx264 и libass и шрифт Bahnschrift.
Параметр `--fade 0.18` добавляет короткое затемнение и затухание звука на стыках.
