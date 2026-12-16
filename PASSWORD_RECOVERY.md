# Восстановление пароля

Применить миграцию `AddPasswordRecovery` перед запуском новой версии:

```sh
dotnet ef database update --project CRMsystem
```

Переменные Render backend:

- `EMAIL_ADDRESS` — адрес почтового ящика отправителя Boxlane.
- `GMAIL_CLIENT_ID`, `GMAIL_CLIENT_SECRET`, `GMAIL_REFRESH_TOKEN` — серверные OAuth credentials. Refresh token должен иметь scope `https://www.googleapis.com/auth/gmail.send`; ящик должен соответствовать EMAIL_ADDRESS. OAuth не используется для входа пользователей. Для стабильного refresh token настройте production consent screen Google.
- `PASSWORD_RESET_HMAC_SECRET` — отдельный случайный секрет минимум 32 байта (рекомендуется 32 случайных байта в Base64). Не переиспользовать Jwt_Secret. При замене секрета выданные коды становятся недействительными.
- `TRUSTED_PROXY_IPS` — при необходимости список доверенных IP reverse proxy через запятую. Укажите фактические адреса инфраструктуры Render. X-Forwarded-For принимается только от доверенного proxy; не разрешайте произвольные источники. Без настройки за недоверенным proxy IP-лимит будет общим для пользователей этого proxy.

Существующие Jwt_*, подключение PostgreSQL, Frontend__Origin / Authentication__CrossSiteCookie и VITE_API_URL сохраняются. Секреты задаются только на backend. SMTP не используется.

POST /api/auth/password-recovery/request: email. Публичный ответ одинаков для неизвестного, отключённого аккаунта, email-лимита и сбоя доставки. Ответ не гарантирует доставку; при отсутствии письма можно повторить позже. Лимиты: 60 секунд между письмами, 5 запросов на email в час, 20 на IP в час, дополнительно 30 HTTP запросов на IP в минуту. Лимиты отправки сохраняются в PostgreSQL; минутный HTTP лимит действует в пределах процесса. Ключи глобальной технической таблицы RecoveryRateBuckets — HMAC, без email/IP. Старые записи можно периодически удалять по WindowStart старше суток.

POST /api/auth/password-recovery/reset: email, code, password. Код действует 10 минут, максимум 5 попыток; повторная отправка заменяет код. Успех атомарно меняет хэш пароля и версию сессии. Все прежние JWT (включая старые без версии) перестают проходить проверку. JWT по-прежнему хранится в HttpOnly cookie. Email остаётся глобально уникальным, как требует существующий вход без выбора компании.

Ручная проверка:
1. Войти, сохранить открытой авторизованную вкладку. В другой вкладке открыть вход → «Забыли пароль?».
2. Ввести email действующего пользователя, получить письмо от Boxlane, ввести код и два одинаковых новых пароля.
3. Перейти ко входу: новый пароль работает, старый — нет. Запрос в старой авторизованной вкладке возвращает 401.
4. Проверить неверный код 5 раз, истечение через 10 минут, использование кода повторно и старый код после повторной отправки. Все отклоняются.
5. Проверить таймер 60 секунд, часовые лимиты и одинаковый ответ для неизвестного/отключённого email. При временно неверных Gmail credentials публичный ответ не меняется, в лог попадает только фиксированное предупреждение.

Проверки без Gmail: `tests/PasswordRecovery.Check` — консольная интеграционная проверка на отдельном локальном PostgreSQL (порт 55439, пользователь recovery с trust auth, БД recovery_check; не использовать production). Применяет миграции и создаёт тестовые записи. `dotnet run --project tests/PasswordRecovery.Check/check.csproj`. Отправитель заменён тестовым: неверный/истёкший код, повторная отправка, попытки, гонка, повторное использование, смена хэша и версии сессий, отказ доставки, неизвестный email, лимиты.

`node tests/password-recovery-browser.mjs` после frontend build проверяет форму через Chrome DevTools с имитацией API; требует локальный Chrome и Node с WebSocket. Проверки backend и браузера выполняются отдельно. Реальная доставка Gmail, настройки Google OAuth, доверенного proxy и cookie на Render требуют проверки в развёрнутом окружении.

Диагностика Gmail: этап refresh_access_token / send_message, HTTP-статус, известные error / reason Google и тип сетевого исключения. Неизвестные коды заменяются на unknown; тела ответов, сообщения исключений, заголовки, email и секреты не записываются. При старте backend выводятся только признаки наличия четырёх Gmail-настроек, без значений. После изменения переменных перезапустите backend.

Проверка диагностики без БД и Gmail: dotnet run --project tests/PasswordRecovery.Check/check.csproj -- --gmail-diagnostics. Показывает только наличие настроек в конфигурации локального запуска ASP.NET Core; проверяет OAuth/Gmail ошибки, сетевые исключения, некорректный JSON и отсутствие секретов в логах.

Расширенные поля диагностики: GoogleStatus (error.status), GoogleReason (error.errors[].reason), GoogleDetailReasons (error.details[].reason), GoogleMessage (безопасное каноническое описание error.message). Произвольный текст заменяется на [redacted: unrecognized message], неизвестные коды — unknown. SERVICE_DISABLED/accessNotConfigured указывают на отключённый Gmail API в OAuth-проекте; ACCESS_TOKEN_SCOPE_INSUFFICIENT — на недостаточные OAuth scopes.

После каждого обновления access token логируются только GmailSendGranted и ScopesReported. Проверяется точное наличие https://www.googleapis.com/auth/gmail.send в scope реального ответа Google, без вывода списка scopes или токена. Если ScopesReported=False, Google не сообщил scopes: GmailSendGranted=False в таком случае не подтверждает отсутствие разрешения. Более широкие Gmail scopes тоже могут разрешать отправку; отсутствие именно gmail.send само по себе не устанавливает причину 403.
