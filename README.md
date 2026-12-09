# CRMsystem

## Вход

Frontend: React/Vite (`frontend`), backend: монолит ASP.NET Core (`CRMsystem`).
Страница кабинета ещё не реализована: после входа форма показывает подтверждение.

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

Контракт: `POST /api/auth/login`, JSON `{ "email": "…", "password": "…" }`.
Успех — `200` с `{ "expiresAt": "…" }` и cookie `crm_access_token`;
неверные данные — `401`. JWT в JSON не возвращается.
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
