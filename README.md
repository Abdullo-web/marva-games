# Marva Games

Сайт с 13 простыми играми: одному, против компьютера или с другом по ссылке.

Адрес: https://marva.website

## На чём написано

| Язык | За что отвечает | Где лежит |
|---|---|---|
| C# (.NET 10, ASP.NET Core) | Сервер: комнаты, правила игр на двоих, ходы компьютера, рекорды | файлы `.cs` и папка [Games](Games/) |
| JavaScript | Всё, что происходит в браузере: экраны, нажатия, игры для одного | папка [wwwroot/js](wwwroot/js/) |
| CSS | Дизайн: цвета, шрифт, размеры | [wwwroot/style.css](wwwroot/style.css) |
| HTML | Каркас страницы: логотип и поле для ника | [wwwroot/index.html](wwwroot/index.html) |

Базы данных и сторонних библиотек нет. Собирается и запускается через Docker.

## Файлы проекта

```
Program.cs            начало программы: адреса сайта, приём соединений
Room.cs               комнаты: игроки, очередь хода, счёт, чат
Scores.cs             таблицы рекордов
Games/
  Game.cs             общая основа игр на двоих и их список
  SimpleGames.cs      крестики-нолики, камень-ножницы-бумага, 4 в ряд,
                      найди пару, виселица, гонка печати
  BoardGames.cs       морской бой, шашки
  LiveGames.cs        змейка на двоих, пинг-понг
wwwroot/              всё, что загружает браузер
  index.html          каркас страницы
  style.css           дизайн
  js/app.js           список игр, главная, экраны, связь с сервером
  js/solo.js          игры для одного
  js/online.js        как выглядят игры на двоих
  js/util.js          общие помощники: клавиши, свайпы, рисование
MarvaGames.csproj     настройки проекта C#
Dockerfile            как собрать проект
.gitignore            что не попадает в git
.dockerignore         что не попадает в сборку Docker
```

## Архитектура

```
Браузер игрока              HTML, CSS и JavaScript из папки wwwroot
    │
    │  https://marva.website
    ▼
Caddy                       принимает посетителей, отвечает за HTTPS
    │
    ▼
Сервер MarvaGames на C#     Program.cs
    ├── страница, скрипты   папка wwwroot
    ├── /api/scores         Scores.cs → data/scores.json
    └── /ws                 Room.cs → Games/*.cs
```

- `/api/scores`: запросы за рекордами, получить и сохранить.
- `/ws`: постоянное соединение (WebSocket). По нему идут ходы, чат и состояние игры.

Игры работают двумя способами:

- **Для одного.** Игра целиком работает в браузере, код в [solo.js](wwwroot/js/solo.js). Сервер только хранит рекорд.
- **С компьютером или с другом.** Правила и проверка ходов на сервере, в C#. Браузер рисует поле и отправляет ходы.

Поэтому змейка, «Найди пару», виселица и гонка печати написаны дважды: на JavaScript для одного и на C# для двоих. При изменении правил нужно проверить обе версии.

### Путь одного хода

На примере крестиков-ноликов:

1. Игрок нажимает клетку. Функция `xo` в [online.js](wwwroot/js/online.js) отправляет её номер.
2. [app.js](wwwroot/js/app.js) передаёт ход на сервер через `/ws`.
3. [Program.cs](Program.cs) принимает сообщение, а метод `Move` в [Room.cs](Room.cs) проверяет, чей сейчас ход.
4. Класс `TicTacToe` в [SimpleGames.cs](Games/SimpleGames.cs) ставит знак и проверяет победу.
5. Метод `SendState` в [Room.cs](Room.cs) отправляет новое состояние обоим игрокам.
6. Функция `xo` в [online.js](wwwroot/js/online.js) перерисовывает поле.

## Где какая игра

У каждой игры есть короткое имя (id), одинаковое во всех файлах. Чтобы найти весь код игры, достаточно поискать её id по проекту: в VS Code это Cmd+Shift+F.

| Игра | id | Для одного | Класс для двоих | Файл класса | Есть компьютер |
|---|---|---|---|---|---|
| Крестики-нолики | `xo` | нет | `TicTacToe` | [SimpleGames.cs](Games/SimpleGames.cs) | да |
| Камень, ножницы, бумага | `rps` | нет | `RockPaperScissors` | [SimpleGames.cs](Games/SimpleGames.cs) | да |
| 4 в ряд | `connect4` | нет | `ConnectFour` | [SimpleGames.cs](Games/SimpleGames.cs) | да |
| Морской бой | `battleship` | нет | `Battleship` | [BoardGames.cs](Games/BoardGames.cs) | да |
| Шашки | `checkers` | нет | `Checkers` | [BoardGames.cs](Games/BoardGames.cs) | да |
| Пинг-понг | `pong` | нет | `Pong` | [LiveGames.cs](Games/LiveGames.cs) | да |
| Змейка | `snake` | да | `SnakeDuel` | [LiveGames.cs](Games/LiveGames.cs) | нет |
| Найди пару | `memory` | да | `Memory` | [SimpleGames.cs](Games/SimpleGames.cs) | нет |
| Виселица | `hangman` | да | `Hangman` | [SimpleGames.cs](Games/SimpleGames.cs) | нет |
| Гонка печати | `typing` | да | `TypingRace` | [SimpleGames.cs](Games/SimpleGames.cs) | нет |
| 2048 | `2048` | да | нет | | нет |
| Тетрис | `tetris` | да | нет | | нет |
| Сапёр | `mines` | да | нет | | нет |

- Версия для одного: функция с именем id в [solo.js](wwwroot/js/solo.js).
- Вид игры на двоих: функция с именем id в [online.js](wwwroot/js/online.js).

## Где код действий

| Действие | Файл | Что искать |
|---|---|---|
| Какой экран открыть | [app.js](wwwroot/js/app.js) | `route` |
| Главная страница | [app.js](wwwroot/js/app.js) | `openHome` |
| Экран игры для одного, отправка рекорда | [app.js](wwwroot/js/app.js) | `openSolo` |
| Экран игры на двоих, связь с сервером | [app.js](wwwroot/js/app.js) | `openOnline` |
| Клавиши, свайпы, кнопки-стрелки | [util.js](wwwroot/js/util.js) | `onKey`, `directions` |
| Вход в комнату, возврат после обрыва связи | [Room.cs](Room.cs) | `Join` |
| Приём хода, проверка очереди | [Room.cs](Room.cs) | `Move` |
| Правила игры | класс игры в [Games](Games/) | `Move` |
| Ход компьютера | класс игры в [Games](Games/) | `BotMove`, у пинг-понга `Tick` |
| Движение в змейке и пинг-понге | [LiveGames.cs](Games/LiveGames.cs) | `Tick` |
| Что видит каждый игрок | класс игры в [Games](Games/) | `View` |
| Чат | [Room.cs](Room.cs) | `Chat` |
| Кнопка «Играть ещё» | [Room.cs](Room.cs) | `Again` |
| Сохранение рекорда | [Scores.cs](Scores.cs) | `Add` |

Адреса экранов:

| Адрес | Что открывает |
|---|---|
| `/` | главная |
| `/?solo=snake` | игра для одного |
| `/?game=xo&mode=bot` | игра против компьютера |
| `/?game=xo&mode=friend` | новая комната для игры с другом |
| `/?room=КОД` | вход в готовую комнату |

## Где дизайн

Почти весь дизайн в [style.css](wwwroot/style.css). В начале файла цвета, дальше разделы «Главная», «Экран игры» и «Поля». Светлая или тёмная тема выбирается по настройке устройства, поэтому цвета заданы два раза: в `:root` и под `prefers-color-scheme: dark`.

| Что изменить | Что искать в style.css |
|---|---|
| Цвет первого игрока (красный) и второго (синий) | `--p0`, `--p1` |
| Фон страницы, карточек, клеток | `--bg`, `--card`, `--cell` |
| Основной и бледный текст | `--text`, `--soft` |
| Рамки | `--line` |
| Шрифт | `body`, строка `font` |
| Кнопки | `.btn` |
| Карточки игр на главной | `.game` |
| Поле и клетки | `.grid`, `.cell` |
| Доска и шашки (цвета заданы отдельно) | `.draughts`, `.piece` |

Не в `style.css`:

| Что изменить | Файл | Что искать |
|---|---|---|
| Значки игр на главной | [app.js](wwwroot/js/app.js) | `GAMES` |
| Цвета фигур тетриса | [solo.js](wwwroot/js/solo.js) | `COLORS` в функции `tetris` |
| Цвета плиток 2048 | [solo.js](wwwroot/js/solo.js) | `hsl` |
| Картинки «Найди пару» (нужно ровно 8) | [util.js](wwwroot/js/util.js) | `CARD_ICONS` |
| Рисунок виселицы | [util.js](wwwroot/js/util.js) | `GALLOWS` |

## Где что сохраняется

| Что | Где | Когда пропадает |
|---|---|---|
| Рекорды | на сервере, файл `data/scores.json` | не пропадают при перезапуске и обновлении |
| Комнаты, партии, счёт | в памяти сервера, класс `Rooms` в [Room.cs](Room.cs) | при перезапуске или если в комнате 15 минут никого нет |
| Чат | нигде, сервер сразу пересылает его игрокам | при обновлении страницы |
| Ник | в браузере игрока, `localStorage`, ключ `nick` | если очистить данные браузера |
| Ключ игрока, по нему сервер узнаёт его после обрыва связи | в браузере игрока, `sessionStorage`, ключ `id` | когда закрыта вкладка |

Рекорды есть в играх `snake`, `2048`, `tetris`, `typing` (больше значит лучше), `mines` и `memory` (меньше значит лучше). Хранится 10 лучших результатов на игру, по одному на ник.

На сайте файл рекордов лежит в томе Docker `marva-games-data`. Если удалить этот том, рекорды пропадут.

Сервер не проверяет, честный ли рекорд: игры для одного работают в браузере, и опытный человек может отправить любое число. В играх на двоих ход против правил сервер не пропустит.

## Частые правки

| Что изменить | Файл | Что искать |
|---|---|---|
| Название и описание игры | [app.js](wwwroot/js/app.js) | `GAMES` |
| Заголовок на главной | [app.js](wwwroot/js/app.js) | `openHome` |
| Логотип | [index.html](wwwroot/index.html) | `logo` |
| Название вкладки | [index.html](wwwroot/index.html) и [app.js](wwwroot/js/app.js) | `<title>` и `document.title` |
| «Твой ход», «Победа!» и другие статусы | [app.js](wwwroot/js/app.js) | `statusText` |
| Слова виселицы для одного (маленькими буквами, без «ё») | [solo.js](wwwroot/js/solo.js) | `WORDS` |
| Тексты гонки печати, два отдельных списка | [solo.js](wwwroot/js/solo.js) и [SimpleGames.cs](Games/SimpleGames.cs) | `TEXTS` и `Texts` |
| Размер поля и число мин в сапёре | [solo.js](wwwroot/js/solo.js) | `N` и `MINES`; для размера ещё `.mines` в style.css |
| Скорость змейки | [solo.js](wwwroot/js/solo.js) и [LiveGames.cs](Games/LiveGames.cs) | `every(125` и `TickMs => 130`; меньше значит быстрее |
| До скольких очков играть в пинг-понг | [LiveGames.cs](Games/LiveGames.cs) | `Goal` |
| Как часто компьютер ошибается в крестиках-ноликах | [SimpleGames.cs](Games/SimpleGames.cs) | `Next(100) < 20`, это 20% ходов |
| Сила компьютера в пинг-понге | [LiveGames.cs](Games/LiveGames.cs) | `0.85`, это скорость его ракетки |
| Пауза перед ходом компьютера | [Room.cs](Room.cs) | `Task.Delay(600)` |
| Сколько рекордов хранить | [Scores.cs](Scores.cs) | `Take(10)` |

## Как добавить игру

**Для одного:**

1. Добавить строку в `GAMES` в [app.js](wwwroot/js/app.js) с новым id и `solo: true`.
2. Написать функцию с таким же именем в [solo.js](wwwroot/js/solo.js).
3. Если нужны рекорды, указать `score` в `GAMES` и добавить id в `LessIsBetter` в [Scores.cs](Scores.cs).

**Для двоих:**

1. Написать класс в папке [Games](Games/) на основе `Game`: `Move` принимает ход, `View` отдаёт то, что видит игрок. Для игры с компьютером нужен ещё `BotMove`.
2. Вписать игру в `Create` в [Game.cs](Games/Game.cs), а если есть компьютер, то и в `HasBot`.
3. Написать функцию с именем id в [online.js](wwwroot/js/online.js), она рисует поле.
4. Добавить строку в `GAMES` в [app.js](wwwroot/js/app.js) с `friend: true` и, если есть компьютер, `bot: true`.

## Запуск на своём компьютере

Нужен только Docker. Команды выполнять в папке проекта:

```
docker build -t marva-games .
docker run -d --name marva-games -p 127.0.0.1:8090:8080 -v marva-games-data:/app/data marva-games
```

Игра откроется на http://127.0.0.1:8090. После изменений в коде удалить старый контейнер командой `docker rm -f marva-games` и повторить обе команды. Рекорды сохранятся.

## Сайт на сервере

На сервере работают два контейнера Docker: сама игра и Caddy, который отвечает за домен и HTTPS. Сертификат продлевается автоматически, рекорды хранятся в отдельном томе и не пропадают при обновлении.
