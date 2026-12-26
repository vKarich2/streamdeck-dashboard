# Текущее состояние

С этого файла начинает новая сессия. Здесь только то, что верно сейчас: прошлое в [CHANGELOG.md](CHANGELOG.md), решения в [DECISIONS.md](DECISIONS.md). Обновляется командой `/handoff`, каждое направление ведёт свой раздел.

## Коротко
_Обновлено: 2026-12-26 20:10 UTC_

- **Где мы:** собрана бета 0.2.0-beta.1, релиз на GitHub публикует Влад: сессиям Claude создавать релизы запрещено. Архив к опубликованному релизу прикладывает GitHub Actions ([server.yml](../.github/workflows/server.yml)). В ней всё из `main`, №22 (нагрузка ПК) и №25 (громкость, музыка). Установка: [INSTALL.md](INSTALL.md). На другом компьютере её ещё не ставили.
- **Ждём от Влада:** замечания по первой версии ([#5](https://github.com/vKarich2/streamdeck-dashboard/issues/5)), отзыв о сайт-плане.
- **Влад в дороге, с ноутбуком.** iPad и домашний ПК проверяем, когда он вернётся ([#6](https://github.com/vKarich2/streamdeck-dashboard/issues/6)).
- **Очередь задач и приоритеты:** [GitHub Issues](https://github.com/vKarich2/streamdeck-dashboard/issues). Программы и кнопки ([#9](https://github.com/vKarich2/streamdeck-dashboard/issues/9)) Влад отложил: не спрашивать, пока сам не вернётся к теме.

### Что ещё не в `main`
- Ветка `claude/design-sitemap`: сайт-план, pull request ещё не открыт. Возможен конфликт в `docs/CHANGELOG.md`: сохранить записи обеих сторон.
- Код беты: ветка `claude/project-thread-l7enc8`, объединяет №22 и №25. После её слияния эти два pull request отдельно вливать не нужно.

## Программа на ПК
_Обновлено: 2026-12-24 20:23 UTC · в `main` · pull request: [№3](https://github.com/vKarich2/streamdeck-dashboard/pull/3)_

- **Сделано:** основа на C# (.NET 10) в `server/`: трей, раздача панели, WebSocket, привязка по коду, действия из файла настроек, текущий трек. Устройство и запуск: [server/README.md](../server/README.md), формат обмена: [PROTOCOL.md](PROTOCOL.md).
- **Проверено:** 43 теста; [сборка и запуск на Windows в GitHub Actions](https://github.com/vKarich2/streamdeck-dashboard/actions/runs/51659702908); привязка, трек и команда вместе с панелью в Chromium на тестовом сервере. На ноутбуке Влада программа запущена, панель открывается.
- **Не закончено:** настоящие нажатия клавиш, трек из плеера, меню в трее и привязка iPad не проверены ([#5](https://github.com/vKarich2/streamdeck-dashboard/issues/5), [#6](https://github.com/vKarich2/streamdeck-dashboard/issues/6)). Погода в работе ([#7](https://github.com/vKarich2/streamdeck-dashboard/issues/7)): город из геолокации, его можно сменить вручную, откуда брать местоположение, ещё проверяется. Нагрузка ПК сделана, на компьютере Влада не проверена ([#11](https://github.com/vKarich2/streamdeck-dashboard/issues/11)). Нет громкости по программам и микрофона ([#12](https://github.com/vKarich2/streamdeck-dashboard/issues/12)), активной программы ([#10](https://github.com/vKarich2/streamdeck-dashboard/issues/10)).
- **Следующий шаг:** получить замечания Влада по первой версии и завести из них тикеты.
- **Важно знать:** на ноутбуке программа лежит в `D:\Work\streamdeck-dashboard\Dashboard-windows`, запуск через `Dashboard.exe`, .NET не нужен. Готовая сборка в GitHub Actions хранится до 2026-12-31. Адрес для планшета меняется вместе с сетью, новый показан в окне с кодом. Трафик не зашифрован, поэтому в чужой или открытой Wi-Fi сети программу закрывать. Формат обмена сначала менять в `PROTOCOL.md`, потом в коде.

## Панель
_Обновлено: 2026-12-24 20:23 UTC · в `main` · pull request: [№2](https://github.com/vKarich2/streamdeck-dashboard/pull/2), влит вместе с [№3](https://github.com/vKarich2/streamdeck-dashboard/pull/3)_

- **Сделано:** шаблон на Svelte в `web/`: пять экранов по макету 0.1.0, ночная тема, таймер фокуса, ввод кода, режим с примером данных `/?demo`. Устройство: [web/README.md](../web/README.md).
- **Проверено:** в Chromium на 1024×768, сборка проходит автоматическую проверку на Safari 12.
- **Не закончено:** на самом iPad Air 1 не открывали ([#6](https://github.com/vKarich2/streamdeck-dashboard/issues/6)). Кнопки программ намеренно пустые. Переключатель «Режим по программе» пока ни на что не влияет ([#10](https://github.com/vKarich2/streamdeck-dashboard/issues/10)).
- **Следующий шаг:** открыть панель на iPad по списку из [#6](https://github.com/vKarich2/streamdeck-dashboard/issues/6), когда Влад будет дома.
- **Важно знать:** стили только в общем `src/app.css`: стили внутри компонентов Svelte превращает в `:where()`, и Safari 12 их отбрасывает. `ResizeObserver` там тоже нет.

## Громкость и музыка
_Обновлено: 2026-12-26 20:00 UTC · ветка `claude/project-thread-tlo9py` · pull request: [№25](https://github.com/vKarich2/streamdeck-dashboard/pull/25)_

- **Сделано:** общая громкость ([SystemVolume.cs](../server/Dashboard.App/SystemVolume.cs), [Volume.svelte](../web/src/lib/Volume.svelte)), полоса хода трека, трек и управление iPhone по Bluetooth ([Phone.cs](../server/Dashboard.App/Phone.cs), разбор данных в [AppleMedia.cs](../server/Dashboard.Core/AppleMedia.cs)).
- **Проверено:** тесты программы и панели; ползунок и выключение звука в Chromium с тестовым сервером, касанием и мышью.
- **Обложка трека:** [CoverReader.cs](../server/Dashboard.App/CoverReader.cs) берёт её у Windows, [Player.svelte](../web/src/lib/Player.svelte) показывает вместо гор. На ноутбуке 2026-12-26 программа получила обложку от Windows и отдала панели (`media.log`).
- **Проверил Влад на ноутбуке:** трек с ноутбука и уровень громкости видны на панели.
- **Не закончено:** изменение громкости ползунком, обложка и iPhone на ноутбуке не подтверждены ([#23](https://github.com/vKarich2/streamdeck-dashboard/issues/23), [#24](https://github.com/vKarich2/streamdeck-dashboard/issues/24)).
- **iPhone по Bluetooth:** четыре проверки на ноутбуке Влада не удались. Сначала служба Apple Media Service отвечала `Unreachable`, после нового сопряжения Windows назвала LE-часть телефона «4», и поиск по имени её пропускал. Поиск исправлен, на ноутбуке ещё не проверен. Больше не просить Влада заново добавлять iPhone.
- **iPhone через Spotify:** расширение в [extension/](../extension/README.md), приём в [BrowserPlayer.cs](../server/Dashboard.Core/BrowserPlayer.cs). Проверено в Chromium на копии страницы (трек, обложка, кнопки), на ноутбуке 2026-12-26 расширение подключилось, но трека на странице Spotify не нашло: там ничего не играло или страница другая, неизвестно. С версии 0.1.2 `media.log` пишет, какие части страницы найдены. С 0.2.0 у расширения есть окно, там та же причина.
- **Следующий шаг:** Влад ставит расширение и включает музыку на iPhone. Если Bluetooth так и не заработает, а расширение подойдёт, код Bluetooth можно удалить.
- **Важно знать:** у Влада iPhone 18 Pro без Spotify Premium. Источник трека выбирает `MediaState.Pick`: что играет, то и показано, компьютер важнее. Кнопки `media.*` идут на телефон, только пока показан его трек.

## Дизайн
_Обновлено: 2026-12-24 20:23 UTC · ветка `claude/design-sitemap` · pull request: нет_

- **Сделано:** [макет 0.1.0](https://claude.ai/artifact/MS1UuvcM47ENjYnmirrCKK) взят за основу. Собран [сайт-план](https://claude.ai/artifact/MS1UuvcM47ENjYnmirrCKK#page-sitemap), текстом в [SITEMAP.md](https://github.com/vKarich2/streamdeck-dashboard/blob/claude/design-sitemap/docs/SITEMAP.md).
- **Проверено:** на iPad макет не открывали. Влад сайт-план ещё не оценил.
- **Не закончено:** нет макетов экранов «Ввод кода» и «Нет связи» ([#13](https://github.com/vKarich2/streamdeck-dashboard/issues/13)), в панели ввод кода сделан без макета.
- **Следующий шаг:** после согласия Влада с сайт-планом нарисовать эти два экрана.
- **Важно знать:** состав экранов предложил Claude, Влад по отдельности его не подтверждал ([#14](https://github.com/vKarich2/streamdeck-dashboard/issues/14)).

## Документация и инструменты
_Обновлено: 2026-12-24 20:23 UTC · в `main` · pull request: [№19](https://github.com/vKarich2/streamdeck-dashboard/pull/19) вместе с [№1](https://github.com/vKarich2/streamdeck-dashboard/pull/1), [№18](https://github.com/vKarich2/streamdeck-dashboard/pull/18)_

- **Сделано:** `main` назначена основной веткой. Есть команда [`/handoff`](../.claude/skills/handoff/SKILL.md). Тикеты с приоритетами P0–P3 ведутся в GitHub Issues, порядок работы в [TICKETS.md](TICKETS.md).
- **Проверено:** Влад вызвал `/handoff` в новой сессии. Команда не нашлась, потому что её файла тогда не было в `main`; шаги выполнены по файлу из ветки. После слияния вызов не проверяли.
- **Не закончено:** не подтверждено, что новая сессия находит команду сама ([#17](https://github.com/vKarich2/streamdeck-dashboard/issues/17)).
- **Следующий шаг:** вызвать `/handoff` в новой сессии.
- **Важно знать:** документацию править в репозитории, копия в файлах проекта на claude.ai устарела. Скиллы лежат в файлах проекта, папка `skills/`, в репозиторий не входят.
