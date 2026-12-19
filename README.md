# CRMsystem

Automatic request-photo retention, configuration, migration and tests: [PHOTO_CLEANUP.md](PHOTO_CLEANUP.md).

Подробное описание процессов, ролей, статусов, базы данных, API и доступа к файлам: [PROJECT_DESCRIPTION.md](PROJECT_DESCRIPTION.md).

Внесённые исправления безопасности, проверки и оставшиеся вопросы: [SECURITY_FIXES.md](SECURITY_FIXES.md).

## Вход

Frontend: React/Vite (`frontend`), backend: монолит ASP.NET Core (`CRMsystem`).
После входа frontend проверяет сессию через `/api/auth/me` и открывает
раздел «Заявки» (`/staff/requests`). Если сессия не подтверждена, форма показывает
отдельную ошибку и остаётся на странице входа.

1. Для локальной разработки скопируйте `frontend/.env.example` в `frontend/.env.local`. Задайте
   `VITE_API_URL` — полный базовый URL backend без `/api/auth/login`.
   Для локального HTTP-профиля из `launchSettings.json`: `http://localhost:5148`.
   Значение подставляется Vite при сборке; после изменения перезапустите dev-сервер
   или пересоберите frontend. В Development без переменной форма показывает ошибку
   конфигурации. В production отсутствующая или пустая `VITE_API_URL` включает
   same-origin: запросы идут на относительные `/api/*`. Непустой абсолютный URL
   сохраняет прежний режим прямого обращения к backend.
2. Если frontend и API имеют разные origin, задайте backend переменную
   `Frontend__Origin` с точным origin frontend, например `http://localhost:5173`
   (без пути и завершающего `/`). CORS разрешает credentials только этому origin.
   При одном origin эта настройка не нужна.
   В Development backend уже разрешает `http://localhost:5173`; если Vite
   запущен на другом порту, задайте соответствующий `Frontend__Origin`.
3. Существующие настройки backend: `ConnectionStrings_CRMsystem` (либо
   `ConnectionStrings__CRMsystem`), `Jwt_Issuer`, `Jwt_Audience`, `Jwt_Secret`
   (секрет минимум 32 байта). Значения секретов не храните в репозитории.
4. Запуск: `dotnet run --project CRMsystem --launch-profile http`;
   в `frontend`: `npm install`, затем `npm run dev`. Сборка: `npm run build`.

В коде вложенные ключи читаются через `:`: `Frontend:Origin` и
`Authentication:CrossSiteCookie`. В переменных окружения .NET заменяет `__` на `:`;
используйте `Frontend__Origin` и `Authentication__CrossSiteCookie`.

Контракт: `POST /api/auth/login`, JSON `{ "email": "…", "password": "…" }`.
Email ищется глобально после удаления пробелов по краям и приведения к нижнему регистру.
`CompanyId` берётся из записи найденного активного пользователя и включается в JWT.
Успех — `200` с `{ "expiresAt": "…" }` и cookie `crm_access_token`;
неверный email или пароль, а также неактивный аккаунт — `401`. JWT в JSON не возвращается.
Cookie имеет `HttpOnly`, `Path=/`, `SameSite=Lax`, `Expires`, равный сроку JWT,
и всегда `Secure` в production. Внутренние запросы API отправляются с
`credentials: include` и `X-CRM-Request: 1` для изменяющих методов;
публичные клиентские запросы сохраняют `credentials: omit` и Bearer-доступ.
JWT Bearer проверяет подпись, issuer, audience и срок токена из cookie.

Для frontend и API на разных сайтах задайте backend
`Authentication__CrossSiteCookie=true`: cookie получает `SameSite=None; Secure`.
Оба приложения должны работать по HTTPS; браузер может ограничивать сторонние
cookie, поэтому предпочтительно размещение в пределах одного сайта.
При TLS-терминации reverse proxy должен корректно передавать схему запроса
и иметь настроенный доверенный forwarded headers middleware в приложении.
Регистрация и refresh-токены не добавлены.

### Same-origin через Render Static Site

Целевой frontend: `https://fixaura.onrender.com`, upstream API:
`https://fixaura-api.onrender.com`. Дополнительный proxy-сервис не нужен.
Сначала проверьте конфигурацию на staging; следующие шаги выполняются вручную.

1. В **Static Site → Redirects/Rewrites** добавьте правило выше SPA fallback:

   | Source | Destination | Action |
   |---|---|---|
   | `/api/*` | `https://fixaura-api.onrender.com/api/*` | **Rewrite** |
   | `/*` | `/index.html` | Rewrite |

   Используйте Rewrite, а не Redirect. Backend должен оставаться доступен по
   публичному upstream URL. Не направляйте `/api/*` на `index.html`.
2. На backend сохраните `Frontend__Origin=https://fixaura.onrender.com`,
   JWT-настройки, CSRF, rate limits и существующую проверку trusted proxy.
   На время перехода оставьте текущее `Authentication__CrossSiteCookie`, чтобы
   прежние сборки frontend могли продолжать обращаться напрямую к API.
   Проверьте, что `/api/auth/me` через frontend возвращает JSON `401` без сессии,
   `Cache-Control: no-store` и не перенаправляет браузер на upstream.
3. В **Static Site → Environment** удалите `VITE_API_URL` (также из применяемой
   Environment Group) либо задайте пустое значение. Не задавайте `/api`:
   пути запросов уже содержат этот префикс. Пересоберите и опубликуйте frontend;
   простого перезапуска недостаточно, поскольку Vite подставляет переменные при сборке.
   Локальную `frontend/.env.local` с адресом Vite proxy менять не нужно.
4. Проверьте Safari и установленное staff PWA: login идёт на frontend `/api/auth/login`,
   ответ передаёт `Set-Cookie`, следующий `/api/auth/me` отправляет cookie и получает
   `200`. При отказе cookie или ошибке проверки должна появиться ошибка на форме,
   без перехода в рабочий раздел. Старые cookie API-хоста не переносятся:
   после перехода потребуется повторный вход. Обновите старые открытые окна/PWA.
5. После перехода на новую сборку задайте на backend
   `Authentication__CrossSiteCookie=false` и примените настройку redeploy backend.
   Это включает `SameSite=Lax`; `Secure`, `HttpOnly`, срок JWT и SessionVersion
   сохраняются. Повторите вход и проверку сессии. Старые сборки, которые ещё
   обращаются напрямую к API, после этого могут перестать авторизовываться.

Перед завершением перехода проверьте отсутствие CDN-кеширования персональных
API-ответов и `Set-Cookie`, сохранение статусов `401/403/404/429`, CSRF-отказ для
постороннего Origin, корректный клиентский IP для rate limits, multipart-загрузку
фото вплоть до разрешённого приложением размера, публичные ссылки и Bearer-доступ.
Не расширяйте доверие к forwarded headers для обхода ошибок proxy.
URL frontend, PWA scope, manifest и клиентские ссылки при этой схеме не меняются.

Проверки из корня репозитория:

```powershell
node tests/auth-api.mjs
# Собрать same-origin вариант, даже если в локальной .env.local указан API:
Push-Location frontend
$env:VITE_API_URL = ' '
npm.cmd run build
Remove-Item Env:VITE_API_URL
Pop-Location
node tests/auth-browser.mjs
node tests/pwa-browser.mjs
```

`auth-api.mjs` проверяет production/dev-конфигурацию, credentials, CSRF-заголовок,
публичный доступ и последовательность login → me. `auth-browser.mjs` проверяет
форму и передачу настоящей HttpOnly/Secure cookie через локальный HTTP-сервер в
Chrome, без подмены fetch. Тест использует исключение Secure для loopback в Chrome;
он не заменяет проверку TLS, Rewrite Render и физического iOS. Для браузерных тестов
нужен Chrome (нестандартный путь можно задать через `CHROME_PATH`).

## Создание сотрудника

`POST /api/employees` доступен только авторизованным `Owner` и `Manager`.
Тело запроса:

```json
{
  "fullName": "Иван Иванов",
  "email": "employee@example.com",
  "password": "employee-password",
  "role": "Technician"
}
```

Все поля обязательны, `email` должен иметь формат email. Логином служит `email`;
перед проверкой уникальности email обрезается по краям и приводится к нижнему регистру.
`Owner` может создать `Manager`,
`ServiceAdvisor` или `Technician`; `Manager` — только `ServiceAdvisor` или
`Technician`. Создание `Owner` запрещено. Компания берётся из проверенного JWT;
передача `companyId` и других неизвестных полей в JSON отклоняется с `400`.

Успех — `201` с полями `id`, `fullName`, `email`, `role`, `isActive: true`.
Пароль сохраняется только в виде хэша и вместе с хэшем не возвращается.
Невалидные данные — `400`, отсутствие авторизации — `401`, запрещённая роль
или отсутствующий/невалидный `CompanyId` в JWT — `403`, занятый email в любой
компании (включая неактивные аккаунты) — `409`. Уведомления сотруднику не отправляются.

## Просмотр заявок

API доступен ролям `Owner`, `Manager`, `ServiceAdvisor`, `Technician`.
Компания берётся из JWT; несуществующая или чужая заявка возвращает `404`.

- `GET /api/requests?page=1&pageSize=20&search=Toyota&status=0&branchId=…` —
  список без описания и фотографий: `items`, `page`, `pageSize`, `totalCount`, `totalPages`.
  По умолчанию страница 1, размер 20; допустимый размер — от 1 до 100.
  `search`, `status`, `branchId` необязательны. Поиск по имени, телефону, марке и модели
  без учёта регистра; сортировка по дате создания, сначала новые.
- `GET /api/requests/branches` — `id`, `name` филиалов текущей компании для фильтра,
  включая неактивные филиалы, в которых могут оставаться старые заявки.
- `GET /api/requests/{id}` — контакты клиента, автомобиль, описание, филиал с адресом
  и телефоном, статус, дата создания, `photos: [{ id, url }]`, `photosExpireAt`.
  URL подписываются для GET существующим сервисом R2 по сохранённым ObjectKey
  на 30 минут. ObjectKey отдельно не возвращается. Ответы API заявок не кэшируются.

Статусы: `0` — новая, `1` — на рассмотрении, `2` — в работе,
`3` — решена удалённо, `4` — отклонена, `5` — закрыта.
Страница `/requests/{id}` содержит галерею с увеличением и переключением фотографий;
ссылки обновляются перед истечением срока. При возврате к списку сохраняются
поиск, фильтры и страница. Изменение заявок в этом разделе не предусмотрено.

### Перевыпуск секретной клиентской ссылки

Owner и Manager могут перевыпустить ссылку из карточки заявки после подтверждения.
Новая ссылка показывается один раз в открытом окне и доступна для копирования;
при отказе clipboard её можно выделить вручную. Секрет не сохраняется в браузерном
хранилище сотрудника и не записывается в логи. В БД заменяется только существующий
`ClientTokenHash`; миграция не требуется. Статус, данные заявки, фотографии,
назначения, сообщения и история не изменяются.

`POST /api/requests/{id}/client-link/reissue` принимает `{ "version": "…" }`
из поля `clientLinkVersion` ответа `GET /api/requests/{id}`. Ответ содержит
`token` и новую `version`, заголовки запрещают кеширование. Версия — открытая
метка конкурентности, не клиентский секрет и не сохранённый хэш токена.
Устаревшая версия получает `409`: нужно обновить карточку. Два запроса с одной
версией не могут успешно заменить хэш одновременно. Ответы `403/404` сохраняют
ограничения роли и компании; права Owner/Manager на филиалы соответствуют
существующему доступу к заявкам компании (отдельных персональных ACL филиалов нет).

После замены хэша старая ссылка получает `404` при чтении заявки и ответе на
предложение. Клиенту предлагается запросить новую ссылку; её импорт заменяет
старую сохранённую ссылку на том же устройстве. Уже выданные подписанные URL
фотографий имеют собственный срок действия до 30 минут: перевыпуск клиентского
токена их отдельно не отзывает и не удаляет ранее загруженные данные.

Проверки: `dotnet build tests/PasswordRecovery.Check/check.csproj --no-restore`,
затем `dotnet tests/PasswordRecovery.Check/bin/Debug/net10.0/check.dll --security-check`
на изолированном PostgreSQL `127.0.0.1:55441` (`security_test`, право создания БД).
Тест создаёт и удаляет случайную тестовую БД, рабочие connection strings не читает.
После сборки frontend выполните `node tests/pwa-browser.mjs` для проверки
подтверждения, отмены, конфликтов, копирования и недействительных клиентских ссылок.

## Миграции БД

Примените миграции: `dotnet ef database update --project CRMsystem`.
Перед применением `GlobalNormalizedUserEmail` проверьте дубликаты во всей базе:

```sql
SELECT lower(btrim("Email")) AS normalized_email, count(*) AS user_count,
       array_agg("Id") AS user_ids, array_agg("CompanyId") AS company_ids
FROM "Users"
GROUP BY lower(btrim("Email"))
HAVING count(*) > 1;
```

Если запрос вернул строки, разрешите конфликты адресов вручную до применения миграции.
Миграция удаляет индекс `(CompanyId, Email)` и создаёт глобальный уникальный индекс
по вычисляемому `NormalizedEmail = lower(btrim("Email"))` для всех аккаунтов.
Данные пользователей миграция не меняет. База в ходе этой задачи не проверялась.
