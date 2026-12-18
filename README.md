# ResourceBooking

## Опис проєкту

ResourceBooking — клієнт-серверний застосунок для бронювання ресурсів на визначений час. У системі можна переглядати ресурси, створювати та редагувати бронювання, завантажувати фотографії ресурсів, реєструватися і входити в обліковий запис.

Проєкт розробляється в межах дисципліни «Розробка клієнт-серверних застосунків».

## Технології

- C#, .NET 10, ASP.NET Core Web API;
- Entity Framework Core 9, MySQL, Pomelo.EntityFrameworkCore.MySql;
- Swagger / OpenAPI;
- JWT Bearer, BCrypt, Google OAuth 2.0;
- xUnit, Moq, Testcontainers, Coverlet;
- Git.

## Структура проєкту

Проєкт побудований за принципами Clean Architecture:

| Проєкт | Призначення |
|---|---|
| `ResourceBooking.Domain` | Сутності предметної області. |
| `ResourceBooking.Application` | DTO, інтерфейси, валідація та бізнес-логіка. |
| `ResourceBooking.Infrastructure` | Робота з MySQL, репозиторії, міграції та зовнішні інтеграції. |
| `ResourceBooking.Api` | Контролери, конфігурація, автентифікація, фонові задачі та робота з файлами. |
| `ResourceBooking.Tests` | Модульні та інтеграційні тести. |

### Модель даних

- `User` — користувач системи, його ім'я, email, роль, хеш пароля та необов'язковий GoogleId.
- `Resource` — ресурс із назвою, типом, описом, погодинною ціною, власником і фотографією.
- `Booking` — бронювання ресурсу користувачем на певний період зі статусом.
- `RefreshToken` — хеш токена оновлення, ідентифікатор користувача, час створення, строк дії та ознака відкликання.

ER-діаграма початкової моделі розміщена в `docs/ER-Diagram.png`. Зміни структури бази даних описані в міграціях Entity Framework Core.

## Реалізований функціонал

### Етап 1 — структура проєкту та база даних

Створено багатошарову архітектуру, доменні сутності, репозиторії та сервіси. Налаштовано підключення до MySQL, конфігурації сутностей, міграції, перевірку стану API через `/health` та правила форматування коду.

### Етап 2 — REST API

Реалізовано CRUD-операції для ресурсів і бронювань, DTO, валідацію запитів та обробку помилок у форматі Problem Details.

Для списку ресурсів доступні пошук за назвою, фільтрація за типом і ціною, сортування за назвою, ціною або типом. Для бронювань — фільтрація за ресурсом, користувачем, статусом і датою початку, сортування за часом початку, завершення або статусом. Максимальний розмір сторінки — 100 записів.

### Етап 3 — документування, тестування та робота з файлами

- Практична №5: OpenAPI v1, Swagger UI, XML-коментарі, опис DTO та кодів відповідей.
- Практична №6: модульні й інтеграційні тести з xUnit, Moq, WebApplicationFactory та MySQL Testcontainers; конфігурація збору покриття коду.
- Практична №7: завантаження, отримання та видалення фотографій ресурсів. Підтримуються JPEG і PNG, перевіряються розмір, розширення, MIME-тип та сигнатура файла. Файли зберігаються в `uploads/resources`, у БД — `PhotoFileName`. Зовнішнє посилання `PhotoUrl` також підтримується.

Під час створення або оновлення бронювання перевіряється доступність проміжку часу. Точне повторне активне бронювання тим самим користувачем повертає 409, конфлікт часу — 422. Скасоване бронювання не блокує цей проміжок. Перевірка конфліктів не забезпечує атомарності паралельного створення бронювань.

### Етап 4 — конфігурація, фонові задачі, інтеграції та оптимізація

- Практична №8: типізовані налаштування з валідацією під час запуску, окремі конфігурації Development, Staging і Production, User Secrets та змінні середовища.
- Практична №9: фонова обробка підтвердження бронювань через `Channel` і `BackgroundService`. Після створення бронювання повертаються `booking` та `jobId`. Стан задачі доступний через `GET /jobs/{id}`. Надсилання підтвердження імітується, реальні листи не надсилаються. Черга та статуси зберігаються в оперативній пам'яті.
- Практична №10: отримання курсу валют з API НБУ через `HttpClient`, кешування та обчислення довідкової погодинної ціни ресурсу в іншій валюті. За недоступності НБУ гривнева ціна залишається доступною.
- Практична №11: проєкція списків у DTO на стороні БД, підрахунок бронювань у SQL та складений індекс `(ResourceId, Status, StartTime, Id)`. Для вимірювань використовується окрема база `resourcebooking_perf` зі 100 000 бронювань.

Інструкції: [Етап 4](docs/STAGE4.md). Результати експерименту: [протокол вимірювання](docs/stage4-performance-results.md).

### Етап 5 — автентифікація JWT

- Практична №14: реєстрація з унікальним email, валідація даних, хешування паролів BCrypt (work factor 12), роль `client` за замовчуванням.
- Практична №15: вхід через email і пароль, видача підписаного access token (HS256), перевірка JWT, захист маршрутів через `[Authorize]`, підтримка Bearer у Swagger.
- Практична №16: refresh token зі строком дії 30 днів, збереження SHA-256 хешу в MySQL, ротація токенів та відкликання під час виходу. Access token за замовчуванням діє 15 хвилин.

Міграція `AddAuthentication` додає поле `Users.PasswordHash` та таблицю `RefreshTokens`. Користувачі без хешу пароля не можуть входити, але їхні зв'язки з ресурсами та бронюваннями зберігаються.

Автентифікація потрібна для операцій із бронюваннями, зміни ресурсів і фотографій, перегляду фонових задач, отримання профілю та виходу. Каталог ресурсів, отримання фото і цін залишаються публічними. Ролі зберігаються в моделі користувача та JWT; правила доступу описано в етапі 6.

Детальний опис: [Етап 5](docs/STAGE5.md).

### Етап 6 — авторизація та захист від типових атак

- Практична №17: ролі `admin`, `manager`, `client`, policies, перевірка власника ресурсу та користувача бронювання, SQL-фільтрація списків, 401/403. Адміністратор надає та відкликає роль менеджера.
- Практична №18: параметризовані LINQ-запити EF Core, HTML-кодування назви й опису в картці ресурсу, CSP для HTML-картки.
- Практична №19: API приймає JWT через `Authorization: Bearer`, refresh token — у JSON. Звичайні API-запити не використовують кукі для автентифікації, тому окремий antiforgery token не потрібний. Google OAuth на етапі 7 використовує лише службову correlation cookie та state для захисту callback.
- Практична №20: CORS із переліком дозволених origins, HTTPS-перенаправлення, HSTS поза Development, заголовки `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`.

Нової міграції не потрібно: поля `Role`, `OwnerId` і `UserId` уже є у моделі. Налаштування першого адміністратора, матриця доступу та перевірки: [Етап 6](docs/STAGE6.md).

### Етап 7 — зовнішня автентифікація, секрети та валідація

- Практична №21: Google OAuth authorization code flow із PKCE, перевіркою state/correlation cookie та підтвердженого email. Ідентифікатор Google зберігається в MySQL, а система видає власні JWT і refresh tokens.
- Практична №22: зберігання секретів поза Git, захист локальних файлів, безпечні журнали, аудит NuGet і оновлення вразливих залежностей.
- Практична №23: обмеження запиту 1 МіБ (фотозавантаження 11 МіБ), валідація файлів і тексту, захист від mass assignment, безпечні HTTP-помилки.

Додана міграція `AddGoogleLogin`: nullable поле `Users.GoogleId` та унікальний індекс. Реєстрація за паролем та права з етапів 5–6 збережені. Google за замовчуванням вимкнено; для ввімкнення потрібен власний OAuth client.

Детальний запуск, Google Cloud Console, ручна перевірка та пояснення: [Етап 7](docs/STAGE7.md). [Аудит безпеки](docs/security-audit.md).

## Основні маршрути API

| Метод | Маршрут | Призначення | Доступ |
|---|---|---|---|
| GET | `/health` | Стан API | Публічний |
| POST | `/auth/register` | Реєстрація | Публічний |
| POST | `/auth/login` | Вхід | Публічний |
| GET | `/auth/google/login` | Початок Google OAuth (браузер) | Публічний |
| GET | `/auth/google/callback` | Повернення від Google, видача локальних токенів | OAuth state |
| GET | `/auth/me` | Профіль користувача | JWT |
| POST | `/auth/refresh` | Оновлення пари токенів | Refresh token |
| POST | `/auth/logout` | Відкликання refresh token | JWT |
| GET | `/api/resources`, `/api/resources/{id}` | Перегляд ресурсів | Публічний |
| POST / PUT / DELETE | `/api/resources` або `/api/resources/{id}` | Створення, зміна, видалення | Admin або manager (власні) |
| GET | `/api/resources/{id}/photo` | Отримання фотографії | Публічний |
| POST / DELETE | `/api/resources/{id}/photo` | Завантаження / видалення фото | Admin або manager (власні) |
| GET | `/api/resources/{id}/price?currency=USD` | Конвертація ціни | Публічний |
| GET | `/api/bookings`, `/api/bookings/{id}` | Перегляд бронювань | Admin: усі; manager: власні ресурси; client: свої |
| POST | `/api/bookings` | Створення бронювання | Client: своє; admin: усі |
| PUT | `/api/bookings/{id}` | Зміна бронювання | Admin: усі; manager: статус власного ресурсу; client: скасування свого |
| DELETE | `/api/bookings/{id}` | Видалення бронювання | Admin |
| PUT / DELETE | `/api/users/{id}/manager` | Надання / відкликання ролі manager | Admin |
| GET | `/api/resources/{id}/card` | Безпечна HTML-картка | Публічний |
| GET | `/jobs/{id}` | Стан фонової задачі | Admin або власник/ініціатор задачі |

## Запуск проєкту

Потрібні .NET SDK 10, MySQL Server 8, Visual Studio або інше середовище розробки. Для інтеграційних тестів використовується Docker Desktop у режимі Linux containers.

1. Відкрити `ResourceBooking.slnx`. Запустити MySQL Server і за потреби створити базу в MySQL Workbench:

   ```sql
   CREATE DATABASE IF NOT EXISTS resourcebooking_dev;
   ```

2. У PowerShell у корені проєкту налаштувати рядок підключення (замість `YOUR_PASSWORD` вказати свій пароль):

   ```powershell
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Port=3306;Database=resourcebooking_dev;Uid=root;Pwd=YOUR_PASSWORD;" --project ResourceBooking.Api
   ```

3. Один раз згенерувати секрет JWT (якщо вже задано, цей крок пропустити):

   ```powershell
   $bytes = New-Object byte[] 32
   $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
   $rng.GetBytes($bytes)
   $rng.Dispose()
   $secret = [Convert]::ToBase64String($bytes)
   dotnet user-secrets set "Jwt:Secret" $secret --project ResourceBooking.Api
   Remove-Variable secret,bytes,rng
   ```

4. Відновити залежності та зібрати проєкт:

   ```powershell
   dotnet restore
   dotnet build
   dotnet dev-certs https --trust
   ```

5. Застосувати міграції в Package Manager Console:

   ```powershell
   Update-Database -Project ResourceBooking.Infrastructure -StartupProject ResourceBooking.Api -Context AppDbContext
   ```

6. Запустити API:

   ```powershell
   dotnet run --project ResourceBooking.Api --launch-profile https
   ```

Swagger: https://localhost:7140/swagger. Перевірка стану: https://localhost:7140/health. Для захищених маршрутів потрібно отримати `accessToken` через `/auth/login` або Google-вхід і ввести його в поле Authorize у Swagger. Новий користувач має роль client; налаштування адміністратора і менеджерів описано в [STAGE6.md](docs/STAGE6.md).

### Вхід через Google (додаткове налаштування)

Створіть OAuth client типу Web application у Google Cloud Console. Authorized redirect URI: `https://localhost:7140/auth/google/callback`. Далі збережіть власні параметри локально:

```powershell
dotnet user-secrets set "Google:ClientId" "YOUR_CLIENT_ID.apps.googleusercontent.com" --project ResourceBooking.Api
dotnet user-secrets set "Google:ClientSecret" "YOUR_CLIENT_SECRET" --project ResourceBooking.Api
dotnet user-secrets set "Google:Enabled" "true" --project ResourceBooking.Api
```

Після перезапуску відкрийте https://localhost:7140/auth/google/login у браузері. Не використовуйте Swagger для проходження Google-входу. Якщо Google вимкнено, маршрут повертає 503, а звичайна автентифікація працює. При ввімкненні відсутні ключі зупиняють запуск.

## Налаштування

| Середовище | Максимальний розмір фото | Swagger |
|---|---:|---|
| Development | 10 МіБ | Так |
| Staging | 7 МіБ | Ні |
| Production | 5 МіБ | Ні |

Основні секції конфігурації: `ConnectionStrings`, `OpenApi`, `FileStorage`, `BookingConfirmation`, `ExchangeRates`, `Jwt`, `Google`, `Cors`, `HttpsRedirection`. Development дозволяє `http://localhost:3000`; для Production задайте власний origin через `Cors__AllowedOrigins__0`. Для Development секрети зберігаються через User Secrets, для Staging і Production — передаються через захищені змінні середовища `ConnectionStrings__DefaultConnection` та `Jwt__Secret`; для Google також `Google__Enabled`, `Google__ClientId`, `Google__ClientSecret`. Паролі й секретні ключі не слід додавати до репозиторію.

## Тестування

Усі тести (з Docker Desktop):

```powershell
dotnet test ResourceBooking.Tests/ResourceBooking.Tests.csproj
```

Модульні тести (без Docker):

```powershell
dotnet test ResourceBooking.Tests/ResourceBooking.Tests.csproj --filter "FullyQualifiedName~Unit"
```

Тести автентифікації:

```powershell
dotnet test ResourceBooking.Tests/ResourceBooking.Tests.csproj --filter "FullyQualifiedName~AuthTests"
```

Збір покриття інтеграційних тестів:

```powershell
dotnet test ResourceBooking.Tests/ResourceBooking.Tests.csproj --filter "FullyQualifiedName~Integration" --collect:"XPlat Code Coverage" --settings coverlet.runsettings
```

Тестова база MySQL створюється в контейнері окремо від основної бази. Звіт покриття зберігається в `ResourceBooking.Tests/TestResults`.

## Документація та приклади

- `docs/STAGE4.md` — конфігурація, фонові задачі, інтеграція з НБУ, оптимізація.
- `docs/STAGE5.md` — реєстрація, вхід, JWT, refresh token та вихід.
- `docs/STAGE6.md` — ролі, власність, SQL Injection, XSS, CSRF, CORS та HTTPS.
- `docs/STAGE7.md` — Google OAuth, секрети та валідація.
- `docs/security-audit.md` — аудит безпеки та результати перевірок.
- `ResourceBooking.Api/stage7.http` — запити для етапу 7.
- `docs/stage4-performance-results.md` — результати вимірювання продуктивності.
- `docs/stage3-demo-data.sql` — демонстраційні користувачі без паролів.
- `docs/stage4-performance.sql` — SQL-запити для аналізу індексу.
- `ResourceBooking.Api/test.http`, `stage4.http`, `stage5.http`, `stage6.http` — приклади HTTP-запитів.
