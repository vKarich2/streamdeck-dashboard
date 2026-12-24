# Dashboard

Панель управления компьютером с планшета через веб-интерфейс, аналог Stream Deck.

**Стадия:** планирование и дизайн. Код приложения не пишем, пока Влад не скажет начинать.

| Документ | Что внутри |
| --- | --- |
| [DECISIONS.md](docs/DECISIONS.md) | Принятые решения, причины и открытые вопросы |
| [DESIGN.md](docs/DESIGN.md) | Раскладка, цвета, шрифты, поведение, ограничения iPad |
| [CHANGELOG.md](docs/CHANGELOG.md) | История версий и изменений |
| [TICKETS.md](docs/TICKETS.md) | Как ведём тикеты и приоритеты в GitHub Issues |

## Устройства
- Компьютер: Windows 11.
- Планшет: iPad Air 1, горизонтально на подставке, всегда на зарядке, экран всегда включён.

## Где что лежит
- Макет: https://claude.ai/artifact/MS1UuvcM47ENjYnmirrCKK
- Исходники макета по версиям: `design/vX.Y.Z/`, сейчас [0.1.0](design/v0.1.0). Это копия для истории: открывать и нажимать макет нужно по ссылке выше.
- Референс: [youtube-studio-reference.png](design/reference/youtube-studio-reference.png).
- Скиллы для Claude: в файлах проекта Dashboard на claude.ai, папка `skills/`. В репозиторий не входят, это сторонний код.

## Правила
- Работа ведётся по [тикетам](https://github.com/vKarich2/streamdeck-dashboard/issues), порядок описан в [TICKETS.md](docs/TICKETS.md).
- Каждое заметное изменение попадает в [CHANGELOG.md](docs/CHANGELOG.md), каждое решение в [DECISIONS.md](docs/DECISIONS.md).
- Версии: MAJOR.MINOR.PATCH. До первого рабочего приложения версия 0.x: новый вариант дизайна или новая функция повышает MINOR, исправление повышает PATCH.
- Коммиты только на английском, по Conventional Commits, например `feat(deck): add volume mixer`.
