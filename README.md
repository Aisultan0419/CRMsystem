# CRMsystem

Automatic request-photo retention, configuration, migration and tests: [PHOTO_CLEANUP.md](PHOTO_CLEANUP.md).

Подробное описание процессов, ролей, статусов, базы данных, API и доступа к файлам: [PROJECT_DESCRIPTION.md](PROJECT_DESCRIPTION.md).

Внесённые исправления безопасности, проверки и оставшиеся вопросы: [SECURITY_FIXES.md](SECURITY_FIXES.md).

## Вход

Frontend: React/Vite (`frontend`), backend: монолит ASP.NET Core (`CRMsystem`).
После входа открывается раздел «Заявки» (`/requests`).

1. Скопируйте `frontend/.env.example` в `frontend/.env.local`. Задайте
   `VITE_API_URL` — полный базовый URL backend без `/api/auth/login`.
   Для локального HTTP-профиля из `launchSettings.json`: `http://localhost:5148`.
   Значение подставляется Vite при сборке; после изменения перезапустите dev-сервер
   или пересоберите frontend. Без переменной форма показывает ошибку конфигурации.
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
и `Secure` при HTTPS. Все запросы API отправляются с `credentials: include`.
JWT Bearer проверяет подпись, issuer, audience и срок токена из cookie.

Для frontend и API на разных сайтах задайте backend
`Authentication__CrossSiteCookie=true`: cookie получает `SameSite=None; Secure`.
Оба приложения должны работать по HTTPS; браузер может ограничивать сторонние
cookie, поэтому предпочтительно размещение в пределах одного сайта.
При TLS-терминации reverse proxy должен корректно передавать схему запроса
и иметь настроенный доверенный forwarded headers middleware в приложении.
Регистрация и refresh-токены не добавлены.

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
