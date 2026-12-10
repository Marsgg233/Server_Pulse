# ServerPulse

Панель управления игровыми серверами: удалённый доступ к контейнерам, логи, метрики и консоль — с любого ПК через тонкий десктопный клиент на Avalonia. Docker остаётся только на машине-хосте, клиенту он не нужен.

Проект развивается из курсовой работы `GameServerManager` и подготовлен к предзащите диплома.

---

## Что готово к предзащите

- Авторизация по логину и паролю (JWT, PBKDF2-SHA256, 150 000 итераций).
- Разграничение ролей: `Admin` и `Operator`; удаление/prune/удаление образов — только администратор.
- Защита от перебора паролей: не более 10 попыток входа в минуту с одного IP.
- Защищены все операции с контейнерами; анонимно доступны только `/health`, `/api/system/status` и вход.
- SQLite-база пользователей создаётся автоматически, администратор и оператор засеиваются при первом запуске.
- Клиент Avalonia: экран входа с адресом сервера, сохранение последнего адреса, шаблоны игровых серверов, управление контейнерами, логи, метрики, exec-консоль.
- Один запуск на хосте: `Start-ServerPulse.cmd` (сервер + клиент).
- Публичный HTTPS-доступ через `Start-Public.cmd` (localhost.run, без регистрации).
- Демо-режим Docker: все сценарии работают без установленного Docker.
- 16 автотестов (хэширование паролей, демо-адаптер Docker).

---

## Быстрый старт на своём ПК

### Вариант 1. Готовая сборка

1. Запустить `Start-ServerPulse.cmd`.
2. Войти в открывшемся клиенте:
   - адрес: `http://localhost:5056`
   - логин: `admin`
   - пароль: `admin123`

Скрипт сам поднимает API на `0.0.0.0:5056` и открывает клиент. Повторный запуск безопасен: если сервер уже работает, он не запускается второй раз.

### Вариант 2. Из исходников

Требуется .NET 10 SDK.

```powershell
dotnet build GameServerManager.sln
dotnet run --project src/WebAPI/GameServerManager.WebAPI.csproj
dotnet run --project src/GameServerManager.UI/GameServerManager.UI.csproj
```

Пересобрать готовые папки `publish\Server` и `publish\Client`:

```powershell
Publish-All.cmd
```

---

## Подключение с другого ПК

### Вариант A. Публичная HTTPS-ссылка (интернет)

На хосте:

1. Запустить `Start-Public.cmd`.
2. Скрипт поднимет сервер и SSH-туннель через `localhost.run`.
3. В консоли появится ссылка вида `https://xxxxxxxx.app.lhr.life`; она же копируется в буфер обмена и сохраняется в `publish\public-url.txt`.

На клиентском ПК:

1. Скопировать папку `publish\Client` или архив `publish\ServerPulse-Client-win-x64.zip`, распаковать.
2. Запустить `GameServerManager.UI.exe`.
3. Вставить ссылку в поле «Адрес сервера» и войти.

Важно:

- Хост и окно туннеля должны оставаться включёнными.
- Бесплатный домен localhost.run периодически меняется. Если ссылка перестала открываться — снова запустить `Start-Public.cmd` и вставить новую ссылку.
- Туннель даёт HTTPS на участке «клиент → localhost.run»; до локального сервера трафик идёт по localhost.

### Вариант B. Локальная сеть

Подходит, если клиентский ПК в той же сети, что и хост.

1. На хосте один раз выполнить `Allow-Firewall-5056.cmd` от имени администратора.
2. Узнать IP хоста:

   ```powershell
   Get-NetIPAddress -AddressFamily IPv4 |
     Where-Object { $_.IPAddress -notlike '127.*' -and $_.IPAddress -notlike '169.254.*' } |
     Select-Object InterfaceAlias, IPAddress
   ```

3. На клиенте указать `http://<IP-хоста>:5056`, например `http://192.168.0.6:5056`.

### Вариант C. Radmin VPN (резерв)

Если публичный туннель недоступен, а ПК не в одной сети:

1. Установить Radmin VPN на оба ПК и подключить их к одной сети.
2. На клиенте указать Radmin-адрес хоста, например `http://26.38.138.83:5056`.

---

## Учётные записи

Создаются только при пустой базе (файл `serverpulse.db`):

| Логин | Пароль | Роль | Права |
|---|---|---|---|
| `admin` | `admin123` | Admin | всё, включая удаление контейнеров и образов |
| `operator` | `operator123` | Operator | просмотр, создание, запуск, остановка, логи, метрики, exec |

Перед реальной эксплуатацией пароли и `Jwt:Key` обязательно заменить.

---

## Демо-режим и реальный Docker

По умолчанию включён **демо-режим**: приложение не требует Docker и показывает три игровых сервера (Minecraft, CS2, Terraria). Все действия — создание, старт/стоп, логи, метрики, команды — работают на демо-адаптере `DemoDockerService`.

Переключение на реальный Docker:

1. Запустить Docker Desktop и дождаться статуса Engine running.
2. В `publish\Server\appsettings.json` (или `src\WebAPI\appsettings.json`) установить:

   ```json
   "Docker": { "Mode": "Real" }
   ```

3. Перезапустить сервер.

В режиме `Real` используются настоящие контейнеры через Docker.DotNet. Клиенту Docker не нужен ни в одном из режимов.

---

## Безопасность

- Пароли хранятся только как PBKDF2-SHA256-хэши с индивидуальной солью; открытый пароль в БД не попадает.
- JWT подписывается HS256, срок действия — 8 часов; клиент передаёт токен в заголовке `Authorization: Bearer`.
- Все endpoint'ы `/api/servers/*` требуют авторизации. `exec` также защищён.
- Деструктивные операции требуют роль `Admin`.
- Вход ограничен rate limiter'ом: 10 попыток в минуту на IP.
- Swagger включён только в Development.
- Секреты можно переопределять переменными окружения, не коммитя их в репозиторий:

  ```powershell
  $env:Jwt__Key = "новая-длинная-случайная-строка"
  ```

Ограничения демонстрационного стенда: публичный туннель terminated TLS на стороне localhost.run, для продакшена нужен собственный домен и reverse proxy с HTTPS; SQLite подходит для одного хоста, для нескольких узлов — PostgreSQL.

---

## Архитектура

```text
Avalonia UI (клиент)
        │ HTTP + JWT
        ▼
ASP.NET Core WebAPI
        │
        ├── AuthController  ──► AppDbContext (SQLite) ──► User
        ├── ServersController ──► IDockerService
        │                          ├── DockerService (Docker.DotNet)
        │                          └── DemoDockerService (без Docker)
        └── SystemController (публичный статус для экрана входа)
```

Слои:

- `Domain` — сущности (`User`).
- `Application` — интерфейсы и модели (`IDockerService`, `ContainerModel`, `ImageModel`).
- `Infrastructure` — EF Core, SQLite, JWT-хэширование, Docker-адаптеры.
- `WebAPI` — REST API, аутентификация, авторизация, rate limiting.
- `GameServerManager.UI` — Avalonia-клиент (MVVM, CommunityToolkit.Mvvm).
- `tests` — xUnit-тесты.

---

## Основные endpoint'ы

| Метод | Путь | Доступ |
|---|---|---|
| POST | `/api/auth/login` | анонимно, 10 попыток/мин |
| GET | `/api/auth/me` | авторизован |
| GET | `/api/system/status` | анонимно |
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

`/health` возвращает статус сервера без авторизации и используется лаунчером.

---

## Тесты

```powershell
dotnet test GameServerManager.sln
```

Покрыто: уникальность соли, проверка корректного/неверного пароля, устойчивость к повреждённому хэшу, создание контейнера, конфликт порта и имени, старт/стоп, exec на остановленном контейнере, удаление несуществующего контейнера.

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
tests/                    xUnit-тесты
scripts/start-public.ps1  публичный туннель
publish/                  готовые сборки (создаются Publish-All.cmd)
Start-ServerPulse.cmd     сервер + клиент
Start-Public.cmd          сервер + публичная ссылка
Stop-Public.cmd           остановка туннеля
Allow-Firewall-5056.cmd   правило файрвола для локальной сети
```

---

## Частые проблемы

**Клиент пишет «Сервер недоступен».**
Проверить, что сервер запущен: `http://localhost:5056/health` на хосте. Для другого ПК — что открыт порт 5056 и указан правильный IP.

**Публичная ссылка не открывается.**
Бесплатный туннель мог перезапуститься. Запустить `Start-Public.cmd` заново и взять новую ссылку из консоли или `publish\public-url.txt`.

**Порт 5056 занят.**
Остановить старый процесс:

```powershell
Get-NetTCPConnection -LocalPort 5056 -State Listen |
  Select-Object OwningProcess
```

**Docker не запускается.**
Для демонстрации это не нужно: оставить `Docker:Mode = Demo`. Для реального режима запустить Docker Desktop и проверить `docker version`.

**Забыт пароль администратора.**
Остановить сервер, удалить `serverpulse.db` (рядом с исполняемым файлом сервера или в рабочей папке запуска), запустить снова — демо-пользователи создадутся заново.

---

## План развития после предзащиты

1. Аудит действий пользователей (кто запускал/останавливал сервер).
2. Владение серверами и квоты для разных пользователей.
3. RCON/команды для популярных игр вместо универсального `exec`.
4. Резервное копирование миров и конфигов.
5. История метрик и алерты.
6. Переход на PostgreSQL и EF Core migrations.
7. HTTPS с собственным доменом, refresh-токены, 2FA.
8. Мастер создания сервера с проверкой занятости порта и ресурсов.
