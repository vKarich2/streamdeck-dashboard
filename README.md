# Dashboard

Панель управления компьютером с планшета через веб-интерфейс, аналог Stream Deck.

**Стадия:** первая версия. Панель лежит в [web](web/README.md): экраны готовы, кнопки программ пока заготовки. Готова и основа программы на ПК ([server](server/README.md)). Какие программы и кнопки нужны, решим позже.

| Документ | Что внутри |
| --- | --- |
| [HANDOFF.md](docs/HANDOFF.md) | Текущее состояние и следующий шаг, читать первым |
| [INSTALL.md](docs/INSTALL.md) | Установка на компьютер: скачать, запустить, привязать планшет |
| [DECISIONS.md](docs/DECISIONS.md) | Принятые решения, причины и открытые вопросы |
| [SITEMAP.md](docs/SITEMAP.md) | Все экраны, что на них и как между ними переходить |
| [DESIGN.md](docs/DESIGN.md) | Раскладка, цвета, шрифты, поведение, ограничения iPad |
| [PROTOCOL.md](docs/PROTOCOL.md) | Как панель и программа на ПК обмениваются данными |
| [server/README.md](server/README.md) | Программа на ПК: устройство, запуск, настройки, ограничения |
| [extension/README.md](extension/README.md) | Расширение Chrome: трек из вкладки Spotify, установка, ограничения |
| [CHANGELOG.md](docs/CHANGELOG.md) | История версий и изменений |
| [TICKETS.md](docs/TICKETS.md) | Как ведём тикеты и приоритеты в GitHub Issues |

## Устройства
- Компьютер: Windows 11.
- Планшет: iPad Air 1, горизонтально на подставке, всегда на зарядке, экран всегда включён.

## Где что лежит
- Программа на ПК: `server/` (C#, .NET 10). Панель: `web/` (Svelte).
- Макет: https://claude.ai/artifact/MS1UuvcM47ENjYnmirrCKK
- Исходники макета по версиям: `design/vX.Y.Z/`, сейчас [0.1.0](design/v0.1.0). Это копия для истории: открывать и нажимать макет нужно по ссылке выше.
- Референс: [youtube-studio-reference.png](design/reference/youtube-studio-reference.png).
- Скиллы для Claude: в файлах проекта Dashboard на claude.ai, папка `skills/`. В репозиторий не входят, это сторонний код.

## Команды Claude Code
- `/handoff`: записать текущее состояние работы в документацию, сделать коммит и pull request. Можно добавить, что отметить: `/handoff не забудь про Safari 12`. Устройство: [SKILL.md](.claude/skills/handoff/SKILL.md).

## Правила
- Работа ведётся по [тикетам](https://github.com/vKarich2/streamdeck-dashboard/issues), порядок описан в [TICKETS.md](docs/TICKETS.md).
- Каждое заметное изменение попадает в [CHANGELOG.md](docs/CHANGELOG.md), каждое решение в [DECISIONS.md](docs/DECISIONS.md).
- Версии: MAJOR.MINOR.PATCH. До первого рабочего приложения версия 0.x: новый вариант дизайна или новая функция повышает MINOR, исправление повышает PATCH.
- Коммиты только на английском, по Conventional Commits, например `feat(deck): add volume mixer`.
