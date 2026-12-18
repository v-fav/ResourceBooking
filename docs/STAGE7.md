# Етап 7 — зовнішня автентифікація, секрети та валідація

Практичні роботи №21, №22, №23.

## 1. Google OAuth (практична №21)

Google-вхід доповнює звичайний вхід за email і паролем. Google підтверджує особу, а ResourceBooking видає свої access token і refresh token. Права користувача беруться з локальної БД.

### Налаштування

1. Відкрити [Google Cloud Console](https://console.cloud.google.com/) та створити або вибрати проєкт.
2. У розділі Google Auth Platform налаштувати Branding (назву застосунку, контактні email), Audience (External, Testing) і додати свій Google-акаунт у Test users, якщо потрібний тестовий доступ.
3. У Clients створити OAuth client типу Web application. У Authorized redirect URIs вказати точно:

   ```text
   https://localhost:7140/auth/google/callback
   ```

   OAuth client не потребує підключення платної хмарної служби для цієї вправи. Не потрібно створювати API key або service account.
4. Скопіювати Client ID та Client secret. У PowerShell у корені ResourceBooking виконати (підставити власні значення локально):

   ```powershell
   dotnet user-secrets set "Google:ClientId" "YOUR_CLIENT_ID.apps.googleusercontent.com" --project ResourceBooking.Api
   dotnet user-secrets set "Google:ClientSecret" "YOUR_CLIENT_SECRET" --project ResourceBooking.Api
   dotnet user-secrets set "Google:Enabled" "true" --project ResourceBooking.Api
   ```

   Для серверного розгортання: `Google__ClientId`, `Google__ClientSecret`, `Google__Enabled=true`. За замовчуванням Google вимкнений, щоб можна було запускати звичайний API навіть без облікових даних Google. При ввімкненні з порожніми ClientId / ClientSecret API не запуститься.

5. Зупинити старий процес API (Ctrl+C), запустити MySQL, за потреби налаштувати попередні секрети згідно з README. Застосувати готову міграцію:

   ```powershell
   dotnet restore
   dotnet build
   dotnet dev-certs https --trust
   dotnet ef database update --project ResourceBooking.Infrastructure --startup-project ResourceBooking.Api
   ```

   Якщо команда `dotnet ef` відсутня, встановити її: `dotnet tool install --global dotnet-ef --version 9.0.0`. У Visual Studio (Package Manager Console) можна замість останньої команди використати:

   ```powershell
   Update-Database -Project ResourceBooking.Infrastructure -StartupProject ResourceBooking.Api -Context AppDbContext
   ```

   Міграцію `AddGoogleLogin` уже створено. Повторно створювати її не потрібно. Не видаляйте наявну БД.

6. Запустити:

   ```powershell
   dotnet run --project ResourceBooking.Api --launch-profile https
   ```

### Перевірка в браузері

- Відкрити **https://localhost:7140/auth/google/login** у браузері, а не через Swagger Try it out. Має відбутися перенаправлення 302 до Google.
- Увійти у Google-акаунт з email, який ще не використовується в ResourceBooking. Після підтвердження браузер повернеться на callback і отримає JSON:

  ```json
  {
    "accessToken": "<JWT ResourceBooking>",
    "refreshToken": "<refresh token ResourceBooking>",
    "expiresIn": 900
  }
  ```

- У Swagger (https://localhost:7140/swagger) натиснути Authorize і вставити accessToken без слова Bearer. Викликати GET /auth/me. Очікується 200 з локальним ID, email, іменем та роллю client.
- Для перевірки БД у MySQL Workbench:

  ```sql
  SELECT Id, Username, Email, Role,
         GoogleId IS NOT NULL AS HasGoogleId,
         CHAR_LENGTH(PasswordHash) AS HashLength
  FROM Users
  WHERE GoogleId IS NOT NULL;
  SHOW INDEX FROM Users WHERE Key_name = 'IX_Users_GoogleId';
  ```

  Очікується новий користувач з GoogleId, роль client, хеш BCrypt завдовжки 60 символів. Колонка GoogleId допускає NULL для звичайних користувачів. MySQL допускає декілька NULL в унікальному індексі. PasswordHash залишається nullable для старих демонстраційних записів без облікових даних; у нових Google-користувачів він завжди заповнюється хешем випадкового пароля. Це зберігає сумісність з етапами 1–6.

- Знову пройти Google-вхід тим самим акаунтом. ID, хеш і поточна локальна роль не змінюються. Новий refresh token відрізняється від попереднього.
- POST /auth/refresh з отриманим refreshToken має повернути нову пару. Повторна спроба зі старим refreshToken — 401. POST /auth/logout з актуальним JWT та refreshToken — 204; відкликаний refreshToken більше не працює.
- Відкрити https://localhost:7140/auth/google/callback без початку входу або повторно відкрити вже використаний callback — 400. Зміна state або відсутність correlation cookie також дає 400.
- Зареєструвати звичайного користувача з email іншого Google-акаунта, після чого пройти Google-вхід з ним — 409. Акаунти не об'єднуються автоматично. Вхід за довільним паролем у Google-акаунт — 401.
- GET /auth/me без Bearer — 401. Службова cookie не є звичайною автентифікацією API.
- Для вимкнення Google: `dotnet user-secrets set "Google:Enabled" "false" --project ResourceBooking.Api`, потім перезапустити API. GET /auth/google/login — 503, парольний вхід працює як раніше.

Не копіюйте реальні токени, код callback, Client secret та інші секрети у звіт чи коміт. Для скриншотів замажте значення токенів і адресний рядок після повернення з Google.

### Як працює код

- `Api/Controllers/GoogleAuthController.cs`: GET /auth/google/login починає authorization code flow.
- `Api/Auth/GoogleAuthenticationRegistration.cs`: AddGoogle, PKCE, state і службова cookie, перевірка Google ID та підтвердженого email. Обробник Google приймає callback, окремого controller action для callback нема. Секрети читаються з конфігурації. Сторонні OAuth-токени не зберігаються. Повертаються локальні токени в JSON з no-store і no-referrer.
- `Application/Services/AuthService.cs`: пошук за GoogleId, перевірка конфлікту email, створення користувача з роллю client та BCrypt-хешем випадкового пароля, спільний IssueTokensAsync для двох видів входу.
- `Infrastructure/Repositories/AuthRepository.cs`: робота з MySQL, захист від дублювання записів.
- `Domain/Entities/User.cs`, `Infrastructure/Configurations/UserConfiguration.cs`, `Infrastructure/Migrations/20261217200000_AddGoogleLogin.cs`: поле GoogleId, унікальний індекс і міграція.

## 2. Керування секретами (практична №22)

У Development секретні значення знаходяться у .NET User Secrets за вже наявним UserSecretsId. На сервері використовуються захищені змінні середовища або сховище секретів платформи. User Secrets не шифрує локальний файл, тому треба захищати профіль Windows. Пріоритет: appsettings.json → appsettings середовища → User Secrets (Development) → змінні середовища → аргументи запуску.

Перевірити вправу з окремим навчальним сховищем (вона не впливає на секрети API):

```powershell
dotnet user-secrets set "AuditDemo:Message" "practice-only" --id resourcebooking-audit-practice-22
dotnet user-secrets list --id resourcebooking-audit-practice-22
dotnet user-secrets remove "AuditDemo:Message" --id resourcebooking-audit-practice-22
dotnet user-secrets list --id resourcebooking-audit-practice-22
```

Додано правила .gitignore. Не зберігаємо паролі, токени або URL із секретами у логах. Для NBU API автоматичні HTTP-журнали прибрано; сервіс повідомляє лише тип помилки або код відповіді. Google OAuth не записує деталі помилок провайдера. Загальний обробник помилок повертає ProblemDetails без внутрішніх винятків.

Якщо секрет потрапив у Git, його треба замінити в провайдера, оновити конфігурацію і відкликати старе значення. При заміні JWT-ключа всі старі access tokens перестають діяти; за потреби відкликаються refresh tokens окремо.

Детальний аудит і чек-лист: [security-audit.md](security-audit.md).

## 3. Захист вхідних даних (практична №23)

- DTO приймають лише дозволені поля. Спроби надіслати role, googleId, passwordHash, id, photoFileName не впливають на сутності. Ролі й службові поля задає сервер.
- Збережені правила етапу 6: manager створює власні ресурси та не може передати чужий OwnerId; admin має право вказати наявного власника. Client не може підмінити UserId бронювання або статус при створенні. Це свідома особливість моделі ResourceBooking, а не загальне присвоєння полів.
- NoControlCharactersAttribute забороняє керувальні символи в імені, назві, типі, email і фільтрах; в описі дозволені CR/LF. TrimmedMinLengthAttribute не дозволяє обходити мінімальну довжину назви пробілами.
- Ім'я та email нормалізуються; назва, тип, опис, посилання на фото очищуються від крайніх пробілів. Пошук і фільтр типу вже використовують Trim(). Пароль і refresh token не обрізаються.
- Загальна межа тіла HTTP — 1 МіБ, для POST /api/resources/{id}/photo — 11 МіБ з урахуванням multipart. Максимум самого файлу задається FileStorage:MaxFileSizeMb (1–10 МіБ); перевіряються MIME, розширення, сигнатура, кількість файлів. Неприйнятний файл — 400, перевищення загального ліміту — 413.
- Помилки перетворення JSON не містять внутрішніх типів .NET. Неочікуваний виняток — 500 із загальним повідомленням. Помилки даних — 400.

### Приклади ручної перевірки

HTTP-запити у `ResourceBooking.Api/stage7.http` (підставити власні токени та ID лише локально). У Swagger можна виконати звичайні JSON-запити. Для Google використовувати браузер.

1. POST /auth/register з role=admin і googleId=anything — 201, роль client, GoogleId у БД NULL.
2. POST /auth/register з username="Bad\nName" — 400; акаунт не створюється.
3. GET /api/resources?search=bad%0Aquery — 400.
4. Як manager або admin створити ресурс з name="  Stage7 room  ", type="  Room  " та description="Перший абзац\nДругий абзац" — 201, зайві пробіли видалені, переноси збережені.
5. Для manager чужий ownerId — 403. Для того самого ресурсу передавання photoFileName через звичайний POST не встановить файл.
6. POST /api/resources з ownerId="text" та правильним токеном менеджера — 400 без System.Int32 або стека.
7. Для перевірки 413 у PowerShell:

   ```powershell
   New-Item -ItemType Directory -Force TestResults
   ('{"padding":"' + ('x' * (1024 * 1024)) + '"}') | Set-Content TestResults/large-request.json -Encoding UTF8
   curl.exe -s -k -i -X POST "https://localhost:7140/auth/register" -H "Content-Type: application/json" --data-binary "@TestResults/large-request.json"
   ```

   Очікується 413, "Request body too large". Параметр -k у прикладі призначений лише для локального тестового HTTPS; не застосовуйте його до зовнішніх серверів.

## 4. Тести

```powershell
dotnet test ResourceBooking.Tests/ResourceBooking.Tests.csproj --filter "FullyQualifiedName~Unit"
dotnet test ResourceBooking.Tests/ResourceBooking.Tests.csproj --filter "FullyQualifiedName~Stage7Tests"
dotnet test ResourceBooking.Tests/ResourceBooking.Tests.csproj
```

Інтеграційні тести створюють окрему MySQL БД через Docker Desktop. Тест Google використовує контрольовані відповіді провайдера, а не справжній Google-акаунт. Справжній вхід потребує власного OAuth client і ручної перевірки браузером.

## 5. Джерела

- [Microsoft Learn — Google external login](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/social/google-logins?view=aspnetcore-10.0)
- [Microsoft Learn — Kestrel request body limits](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/servers/kestrel/options?view=aspnetcore-10.0)
- Практичні роботи №21–23.
