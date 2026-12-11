# ServerPulse

Панель управления игровыми серверами: контейнеры, логи, метрики и консоль — в одном десктопном приложении. Хост с Docker держит игровые серверы, администраторы и операторы подключаются с других ПК через тонкий клиент Avalonia.

В поставке — один файл `ServerPulse.exe`: внутри уже лежат self-contained сервер, клиент и .NET-рантайм. Устанавливать .NET на хост не нужно. Docker нужен только на машине, где реально работают игровые серверы.

---

## Возможности

- Вход по логину и паролю: JWT HS256, PBKDF2-SHA256, 150 000 итераций.
- Роли `Admin` и `Operator`; деструктивные операции доступны только администратору.
- Защита от перебора паролей: не более 10 попыток входа в минуту с одного IP.
- Все операции с контейнерами закрыты авторизацией; анонимно доступны только `/health`, `/api/system/status` и вход.
- Управление контейнерами: создание, запуск, остановка, удаление, prune, образы.
- Логи, метрики, exec-консоль и список игровых шаблонов (Minecraft, CS2, Terraria, Valheim).
- SQLite-база создаётся автоматически; пользователи засеиваются при первом запуске.
- Единый `ServerPulse.exe`: распаковка, скрытый запуск API, ожидание `/health`, открытие клиента.
- Публичный HTTPS-доступ одной кнопкой через localhost.run, без регистрации и открытых портов.
- Данные и ключи хранятся в `%LOCALAPPDATA%\ServerPulse`, поэтому exe можно переносить между папками и обновлять без потери базы.

---

## Один файл — `ServerPulse.exe`

1. Запустить `ServerPulse.exe` из `release` или `publish`.
2. При первом запуске компоненты распаковываются в `%LOCALAPPDATA%\ServerPulse\app\<hash>` (обычно 10–20 секунд).
3. API поднимается на `0.0.0.0:5056` без консольного окна. Лаунчер ждёт ответа `/health` и запускает клиент.
4. Войти: `admin` / `admin123` (пароль нужно сменить перед реальной эксплуатацией).

Что важно знать:

- .NET, Docker и отдельный запуск сервера на клиентском ПК не нужны. Docker требуется только на хосте.
- Пока клиент открыт, сервер работает. Клиент можно свернуть — это не остановит API.
- **Закрытие клиента останавливает сервер и публичный туннель.** Лаунчер завершает только те процессы, которые запустил сам; уже работавший внешний сервер на порту 5056 не трогается.
- Кнопка **«Свернуть в трей»** скрывает окно лаунчера, но не останавливает сервер. Закрытие клиента по-прежнему завершает приложение.
- Кнопка **«Остановить и выйти»** (в окне или меню трея) останавливает сервер, туннель и клиент.
- Если лаунчер завершится аварийно, дочерние процессы будут убиты Job Object'ом Windows — «висящих» `GameServerManager.WebAPI.exe` не останется.
- Логи: `%LOCALAPPDATA%\ServerPulse\logs\server.log` и `tunnel.log`.
- База: `%LOCALAPPDATA%\ServerPulse\data\serverpulse.db`.
- Ключ подписи JWT: `%LOCALAPPDATA%\ServerPulse\config\jwt.key` (генерируется один раз).
- Размер `ServerPulse.exe` — около 193 МБ: внутри self-contained сервер, клиент и .NET-рантайм.
- При первом запуске Windows SmartScreen может предупредить: «Подробнее» → «Выполнить всё равно».

Классический запуск из папок для разработки: `Start-ServerPulse.cmd`, `Start-Server.cmd`, `Start-Client.cmd`.

---

## Быстрый старт

### Готовая сборка

1. Запустить Docker Desktop на хосте и дождаться статуса Engine running.
2. Запустить `ServerPulse.exe`.
3. Войти в открывшемся клиенте:
   - адрес: `http://localhost:5056`
   - логин: `admin`
   - пароль: `admin123`
4. При необходимости открыть публичную ссылку или локальную сеть (см. ниже).

Повторный запуск безопасен: если сервер уже слушает порт 5056, второй экземпляр не стартует и просто откроет клиент.

### Из исходников

Требуется .NET 10 SDK и Docker Desktop для реальных контейнеров.

```powershell
dotnet build GameServerManager.sln
dotnet test GameServerManager.sln
dotnet run --project src/WebAPI/GameServerManager.WebAPI.csproj
dotnet run --project src/GameServerManager.UI/GameServerManager.UI.csproj
```

Полная сборка релиза:

```powershell
Publish-All.cmd
```

или напрямую:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\Build-Release.ps1
```

Скрипт останавливает запущенные экземпляры, публикует сервер и клиент, собирает `ServerPulse.exe`, клиентский ZIP, полный релизный ZIP и контрольные суммы.

---

## Сборка релиза

`scripts\Build-Release.ps1` создаёт:

| Файл | Назначение |
|---|---|
| `release\ServerPulse.exe` | всё в одном для ПК-хоста |
| `release\ServerPulse-Client-win-x64.zip` | тонкий клиент для другого ПК |
| `release\ServerPulse-1.0.0-win-x64.zip` | полный архив релиза: exe, клиент, README |
| `release\README.md` | инструкция |
| `release\SHA256SUMS.txt` | контрольные суммы файлов |

Отключить полный архив, если нужны только отдельные файлы:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\Build-Release.ps1 -NoZip
```

Проверка суммы перед запуском:

```powershell
Get-FileHash .\ServerPulse.exe -Algorithm SHA256
Get-Content .\SHA256SUMS.txt
```

---

## Публикация на GitHub

Готовые файлы лежат в `release\`. Вариант через GitHub CLI:

```powershell
gh release create v1.0.0 `
  release\ServerPulse.exe `
  release\ServerPulse-Client-win-x64.zip `
  release\ServerPulse-1.0.0-win-x64.zip `
  release\SHA256SUMS.txt `
  --title "ServerPulse 1.0.0" `
  --notes "Первый публичный релиз: JWT-авторизация, роли, управление Docker-контейнерами, удалённый доступ и единый Windows-дистрибутив."
```

Через сайт GitHub:

1. Открыть репозиторий → **Releases** → **Draft a new release**.
2. Указать тег `v1.0.0` и заголовок `ServerPulse 1.0.0`.
3. Прикрепить файлы из `release\` в разделе **Attach binaries**.
4. Нажать **Publish release**.

`release\` и `publish\` исключены из git: в репозиторий попадают исходники и скрипты, а бинарники — в GitHub Releases.

---

## Подключение с другого ПК

### Публичная HTTPS-ссылка

На хосте:

1. Запустить `ServerPulse.exe` и оставить клиент открытым (можно свернуть).
2. Нажать **«Публичная ссылка»** в окне лаунчера или в меню иконки в трее.
3. Через несколько секунд появится адрес вида `https://xxxxxxxx.app.lhr.life`. Он копируется в буфер обмена и сохраняется в `%LOCALAPPDATA%\ServerPulse\public-url.txt`.

На клиентском ПК:

1. Распаковать `ServerPulse-Client-win-x64.zip`.
2. Запустить `GameServerManager.UI.exe`.
3. Вставить ссылку в поле «Адрес сервера» и войти.

Особенности:

- Хост должен оставаться включённым, а клиент на хосте — открытым: его закрытие останавливает сервер.
- Бесплатный домен localhost.run может меняться. Если ссылка перестала открываться, нажать «Публичная ссылка» ещё раз и взять новый адрес.
- Лаунчер проверяет туннель раз в минуту. Если ссылка перестала отвечать, нажатие кнопки перезапускает туннель.
- HTTPS действует на участке «клиент → localhost.run»; до локального API трафик идёт по localhost.

### Локальная сеть

1. На хосте один раз выполнить `Allow-Firewall-5056.cmd` от имени администратора.
2. Узнать IP хоста:

   ```powershell
   Get-NetIPAddress -AddressFamily IPv4 |
     Where-Object { $_.IPAddress -notlike '127.*' -and $_.IPAddress -notlike '169.254.*' } |
     Select-Object InterfaceAlias, IPAddress
   ```

3. На клиенте указать `http://<IP-хоста>:5056`, например `http://192.168.0.6:5056`.

### Radmin VPN

Если публичный туннель недоступен, а ПК не в одной сети:

1. Установить Radmin VPN на оба ПК и подключить их к одной сети.
2. На клиенте указать Radmin-адрес хоста, например `http://26.38.138.83:5056`.

---

## Docker на хосте

ServerPulse работает с реальным Docker через Docker.DotNet. Docker Desktop должен быть установлен и запущен на хосте; клиенту Docker не нужен.

Проверка:

```powershell
docker version
docker ps
```

Если Docker не запущен, вход в панель работает, но список контейнеров вернёт ошибку подключения к Docker API. Запустите Docker Desktop и повторите операцию.

Шаблоны игровых серверов создают обычные контейнеры. Первый запуск может скачивать образ (Minecraft, CS2, Terraria, Valheim), поэтому нужен интернет и свободное место на диске.

---

## Учётные записи

Создаются только при пустой базе:

| Логин | Пароль | Роль | Права |
|---|---|---|---|
| `admin` | `admin123` | Admin | всё, включая удаление контейнеров и образов |
| `operator` | `operator123` | Operator | просмотр, создание, запуск, остановка, логи, метрики, exec |

Сменить пароли и ключ подписи можно в базе/конфигурации до реальной эксплуатации. При запуске через лаунчер ключ JWT создаётся автоматически в `%LOCALAPPDATA%\ServerPulse\config\jwt.key`; при запуске из исходников используется `Jwt:Key` из `appsettings.json` или переменная окружения `Jwt__Key`.

---

## Безопасность

- Пароли хранятся только как PBKDF2-SHA256-хэши с индивидуальной солью; открытый пароль в БД не попадает.
- JWT подписывается HS256, срок действия — 8 часов; клиент передаёт токен в заголовке `Authorization: Bearer`.
- Все endpoint'ы `/api/servers/*` требуют авторизации, включая `exec`.
- Деструктивные операции требуют роль `Admin`.
- Вход ограничен rate limiter'ом: 10 попыток в минуту на IP.
- Swagger включён только в Development.
- Секреты можно переопределять переменными окружения, не коммитя их в репозиторий:

  ```powershell
  $env:Jwt__Key = "новая-длинная-случайная-строка"
  ```

Ограничения текущей версии: публичный туннель завершает TLS на стороне localhost.run; для продакшена нужен собственный домен и reverse proxy с HTTPS. SQLite подходит для одного хоста; для нескольких узлов нужен PostgreSQL.

---

## Архитектура

```text
Avalonia UI (клиент)
        │ HTTP + JWT
        ▼
ASP.NET Core WebAPI
        │
        ├── AuthController  ──► AppDbContext (SQLite) ──► User
        ├── ServersController ──► IDockerService ──► DockerService (Docker.DotNet)
        └── SystemController (публичный статус для экрана входа)

ServerPulse.exe (лаунчер)
        ├── распаковывает сервер и клиент
        ├── запускает WebAPI без консоли и ждёт /health
        ├── запускает клиент
        ├── держит процессы в Job Object
        └── поднимает SSH-туннель localhost.run по кнопке
```

Слои:

- `Domain` — сущности (`User`).
- `Application` — интерфейсы и модели (`IDockerService`, `ContainerModel`, `ImageModel`).
- `Infrastructure` — EF Core, SQLite, JWT-хэширование, Docker-адаптер.
- `WebAPI` — REST API, аутентификация, авторизация, rate limiting.
- `GameServerManager.UI` — Avalonia-клиент (MVVM, CommunityToolkit.Mvvm).
- `Launcher` — единый `ServerPulse.exe`: распаковка, запуск, трей, публичный туннель.
- `tests` — xUnit-тесты.

---

## Основные endpoint'ы

| Метод | Путь | Доступ |
|---|---|---|
| POST | `/api/auth/login` | анонимно, 10 попыток/мин |
| GET | `/api/auth/me` | авторизован |
| GET | `/api/system/status` | анонимно |
| GET | `/health` | анонимно |
| GET | `/api/servers` | авторизован |
| POST | `/api/servers/start` | авторизован |
| POST | `/api/servers/{id}/start-existing` | авторизован |
| POST | `/api/servers/{id}/stop` | авторизован |
| DELETE | `/api/servers/{id}` | Admin |
| POST | `/api/servers/prune` | Admin |
| GET | `/api/servers/{id}/stats` | авторизован |
| GET | `/api/servers/{id}/logs` | авторизован |
| POST | `/api/servers/{id}/exec` | авторизован |
| GET | `/api/servers/images` | авторизован |
| DELETE | `/api/servers/images/{id}` | Admin |

---

## Тесты

```powershell
dotnet test GameServerManager.sln
```

Покрыто: уникальность соли, проверка корректного и неверного пароля, устойчивость к повреждённому хэшу, выбор контейнера и сброс ввода команды в модели представления.

---

## Структура репозитория

```text
GameServerManager.sln
src/
  Domain/                 сущности
  Application/            интерфейсы и модели
  Infrastructure/         EF Core, безопасность, Docker
  WebAPI/                 REST API
  GameServerManager.UI/   Avalonia-клиент
  Launcher/               единый ServerPulse.exe
tests/                    xUnit-тесты
assets/                   иконка ServerPulse.ico / .png
docs/                     технические документы
scripts/Build-Release.ps1 сборка лаунчера и релизных файлов
scripts/start-public.ps1  публичный туннель (резервный запуск)
scripts/make-icon.ps1     пересоздание иконки из картинки
release/                  готовые файлы для GitHub Releases
publish/                  промежуточные сборки
Start-ServerPulse.cmd     сервер + клиент без лаунчера
Start-Public.cmd          сервер + публичная ссылка без лаунчера
Stop-Public.cmd           остановка туннеля
Allow-Firewall-5056.cmd   правило файрвола для локальной сети
```

---

## Частые проблемы

**Клиент не запускается или SmartScreen блокирует файл.**
Файл собран без цифровой подписи. В окне SmartScreen нажать «Подробнее» → «Выполнить всё равно». Если файл скачан из интернета, открыть свойства и поставить «Разблокировать».

**Клиент пишет «Сервер недоступен».**
Проверить `http://localhost:5056/health` на хосте. Для другого ПК — что открыт порт 5056 и указан правильный IP.

**Список контейнеров не загружается.**
Проверить, что Docker Desktop запущен и `docker ps` работает в том же сеансе пользователя.

**Публичная ссылка не открывается.**
Туннель мог перезапуститься. Нажать «Публичная ссылка» ещё раз и взять новый адрес из окна, буфера обмена или `public-url.txt`.

**Порт 5056 занят.**

```powershell
Get-NetTCPConnection -LocalPort 5056 -State Listen |
  Select-Object OwningProcess
```

Остановить старый процесс или перезагрузить ПК. Лаунчер не убивает внешний сервер, который уже слушает порт.

**Забыт пароль администратора.**
Остановить приложение, удалить `%LOCALAPPDATA%\ServerPulse\data\serverpulse.db`, запустить снова — пользователи создадутся заново. Вместе с базой удалятся все данные.

**Нужно сбросить настройки полностью.**
Закрыть приложение и удалить `%LOCALAPPDATA%\ServerPulse`. При следующем запуске всё создастся заново.

---

## Планы развития

1. Аудит действий пользователей.
2. Владение серверами и квоты для разных пользователей.
3. RCON/команды для популярных игр вместо универсального `exec`.
4. Резервное копирование миров и конфигов.
5. История метрик и алерты.
6. PostgreSQL и EF Core migrations.
7. HTTPS с собственным доменом, refresh-токены, 2FA.
8. Мастер создания сервера с проверкой занятости порта и ресурсов.
