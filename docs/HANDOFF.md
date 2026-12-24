# Текущее состояние

С этого файла начинает новая сессия. Здесь только то, что верно сейчас: прошлое в [CHANGELOG.md](CHANGELOG.md), решения в [DECISIONS.md](DECISIONS.md). Обновляется командой `/handoff`, каждое направление ведёт свой раздел.

## Коротко
_Обновлено: 2026-12-24 20:22 UTC_

- **Где мы:** первая версия (панель и программа на ПК) собрана и запущена на ноутбуке Влада, ждёт его ревью. Весь код пока в открытых pull request, в `main` только документация и макет.
- **Ждём от Влада:** замечания по первой версии ([#5](https://github.com/vKarich2/streamdeck-dashboard/issues/5)), отзыв о сайт-плане, город для погоды ([#7](https://github.com/vKarich2/streamdeck-dashboard/issues/7)), слияние pull request.
- **Влад в дороге, с ноутбуком.** iPad и домашний ПК проверяем, когда он вернётся ([#6](https://github.com/vKarich2/streamdeck-dashboard/issues/6)).
- **Очередь задач и приоритеты:** [GitHub Issues](https://github.com/vKarich2/streamdeck-dashboard/issues). Программы и кнопки ([#9](https://github.com/vKarich2/streamdeck-dashboard/issues/9)) Влад отложил: не спрашивать, пока сам не вернётся к теме.

### Открытые pull request
Каждый по отдельности сливается в `main` чисто, но между собой они конфликтуют в документации (проверено `git merge-tree`). После каждого слияния следующую ветку нужно обновить из `main`, сохранив записи обеих сторон.

| Порядок | Что | Конфликты |
| --- | --- | --- |
| 1 | [№19](https://github.com/vKarich2/streamdeck-dashboard/pull/19): этот файл и команда `/handoff`, включает [№1](https://github.com/vKarich2/streamdeck-dashboard/pull/1) | нет |
| 2 | [№3](https://github.com/vKarich2/streamdeck-dashboard/pull/3): программа на ПК, включает панель из [№2](https://github.com/vKarich2/streamdeck-dashboard/pull/2). Слить после ревью первой версии | `README.md`, `DECISIONS.md` |
| 3 | [№18](https://github.com/vKarich2/streamdeck-dashboard/pull/18): порядок работы с тикетами | `CHANGELOG.md`, `DECISIONS.md` |
| 4 | Ветка `claude/design-sitemap`: сайт-план, pull request ещё не открыт | `CHANGELOG.md` |

## Программа на ПК
_Обновлено: 2026-12-24 20:22 UTC · ветка `claude/project-thread-dwkvd8` · pull request: [№3](https://github.com/vKarich2/streamdeck-dashboard/pull/3)_

- **Сделано:** основа на C# (.NET 10) в `server/`: трей, раздача панели, WebSocket, привязка по коду, действия из файла настроек, текущий трек. Устройство и запуск: [server/README.md](https://github.com/vKarich2/streamdeck-dashboard/blob/claude/project-thread-dwkvd8/server/README.md), формат обмена: [PROTOCOL.md](https://github.com/vKarich2/streamdeck-dashboard/blob/claude/project-thread-dwkvd8/docs/PROTOCOL.md).
- **Проверено:** 43 теста; [сборка и запуск на Windows в GitHub Actions](https://github.com/vKarich2/streamdeck-dashboard/actions/runs/51659702908); привязка, трек и команда вместе с панелью в Chromium на тестовом сервере. На ноутбуке Влада программа запущена, панель открывается.
- **Не закончено:** настоящие нажатия клавиш, трек из плеера, меню в трее и привязка iPad не проверены ([#5](https://github.com/vKarich2/streamdeck-dashboard/issues/5), [#6](https://github.com/vKarich2/streamdeck-dashboard/issues/6)). Нет погоды ([#7](https://github.com/vKarich2/streamdeck-dashboard/issues/7)), нагрузки ПК ([#11](https://github.com/vKarich2/streamdeck-dashboard/issues/11)), громкости по программам и микрофона ([#12](https://github.com/vKarich2/streamdeck-dashboard/issues/12)), активной программы ([#10](https://github.com/vKarich2/streamdeck-dashboard/issues/10)).
- **Следующий шаг:** получить замечания Влада по первой версии и завести из них тикеты. Затем погода, когда он назовёт город.
- **Важно знать:** на ноутбуке программа лежит в `D:\Work\streamdeck-dashboard\Dashboard-windows`, запуск через `Dashboard.exe`, .NET не нужен. Готовая сборка в GitHub Actions хранится до 2026-12-31. Адрес для планшета меняется вместе с сетью, новый показан в окне с кодом. Трафик не зашифрован, поэтому в чужой или открытой Wi-Fi сети программу закрывать. Формат обмена сначала менять в `PROTOCOL.md`, потом в коде.

## Панель
_Обновлено: 2026-12-24 20:22 UTC · ветка `claude/project-thread-2djqc2`, влита в `claude/project-thread-dwkvd8` · pull request: [№2](https://github.com/vKarich2/streamdeck-dashboard/pull/2)_

- **Сделано:** шаблон на Svelte в `web/`: пять экранов по макету 0.1.0, ночная тема, таймер фокуса, ввод кода, режим с примером данных `/?demo`. Устройство: [web/README.md](https://github.com/vKarich2/streamdeck-dashboard/blob/claude/project-thread-dwkvd8/web/README.md).
- **Проверено:** в Chromium на 1024×768, сборка проходит автоматическую проверку на Safari 12.
- **Не закончено:** на самом iPad Air 1 не открывали ([#6](https://github.com/vKarich2/streamdeck-dashboard/issues/6)). Кнопки программ намеренно пустые. Переключатель «Режим по программе» пока ни на что не влияет ([#10](https://github.com/vKarich2/streamdeck-dashboard/issues/10)).
- **Следующий шаг:** открыть панель на iPad по списку из [#6](https://github.com/vKarich2/streamdeck-dashboard/issues/6), когда Влад будет дома.
- **Важно знать:** стили только в общем `src/app.css`: стили внутри компонентов Svelte превращает в `:where()`, и Safari 12 их отбрасывает. `ResizeObserver` там тоже нет.

## Дизайн
_Обновлено: 2026-12-24 20:22 UTC · ветка `claude/design-sitemap` · pull request: нет_

- **Сделано:** [макет 0.1.0](https://claude.ai/artifact/MS1UuvcM47ENjYnmirrCKK) взят за основу. Собран [сайт-план](https://claude.ai/artifact/MS1UuvcM47ENjYnmirrCKK#page-sitemap), текстом в [SITEMAP.md](https://github.com/vKarich2/streamdeck-dashboard/blob/claude/design-sitemap/docs/SITEMAP.md).
- **Проверено:** на iPad макет не открывали. Влад сайт-план ещё не оценил.
- **Не закончено:** нет макетов экранов «Ввод кода» и «Нет связи» ([#13](https://github.com/vKarich2/streamdeck-dashboard/issues/13)), в панели ввод кода сделан без макета.
- **Следующий шаг:** после согласия Влада с сайт-планом нарисовать эти два экрана.
- **Важно знать:** состав экранов предложил Claude, Влад по отдельности его не подтверждал ([#14](https://github.com/vKarich2/streamdeck-dashboard/issues/14)).

## Документация и инструменты
_Обновлено: 2026-12-24 20:22 UTC · ветка `claude/project-thread-d7xctv` · pull request: [№19](https://github.com/vKarich2/streamdeck-dashboard/pull/19), включает [№1](https://github.com/vKarich2/streamdeck-dashboard/pull/1)_

- **Сделано:** `main` назначена основной веткой. Есть команда [`/handoff`](../.claude/skills/handoff/SKILL.md). Тикеты с приоритетами P0–P3 ведутся в GitHub Issues, порядок работы в [№18](https://github.com/vKarich2/streamdeck-dashboard/pull/18).
- **Проверено:** Влад вызвал `/handoff` в новой сессии. Команда не нашлась, потому что её файла ещё нет в `main`; шаги выполнены по файлу из ветки [№1](https://github.com/vKarich2/streamdeck-dashboard/pull/1).
- **Не закончено:** команда заработает сама не раньше, чем её файл попадёт в `main` ([#17](https://github.com/vKarich2/streamdeck-dashboard/issues/17)).
- **Следующий шаг:** слить [№19](https://github.com/vKarich2/streamdeck-dashboard/pull/19) и снова вызвать `/handoff` в новой сессии.
- **Важно знать:** документацию править в репозитории, копия в файлах проекта на claude.ai устарела. Скиллы лежат в файлах проекта, папка `skills/`, в репозиторий не входят.
