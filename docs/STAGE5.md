# Етап 5. Автентифікація на основі веб-токенів (JWT)

Практичні роботи №14–16. Автентифікація в ResourceBooking реалізована на основі JWT. Для облікових записів використовується сутність `User` з числовим `Id`, `Username`, `Email` та роллю (`admin`, `manager`, `client`).

## 1. Запуск у Visual Studio / Windows

Відкрийте `ResourceBooking.slnx`. Запустіть MySQL Server. Для наявної бази не потрібно видаляти таблиці, створювати нову міграцію або заново налаштовувати підключення, якщо воно вже є в user secrets. Структуру БД оновлює міграція `AddAuthentication`. Для нової БД виконайте в MySQL Workbench:

```sql
CREATE DATABASE IF NOT EXISTS resourcebooking_dev;
```

У терміналі PowerShell в корені репозиторію, лише якщо рядок підключення ще не заданий:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Port=3306;Database=resourcebooking_dev;Uid=root;Pwd=YOUR_PASSWORD;" --project ResourceBooking.Api
```

Замість `YOUR_PASSWORD` введіть власний пароль MySQL. Згенеруйте секрет JWT один раз (працює також у Windows PowerShell 5.1):

```powershell
$bytes = New-Object byte[] 32
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$rng.GetBytes($bytes)
$rng.Dispose()
$secret = [Convert]::ToBase64String($bytes)
dotnet user-secrets set "Jwt:Secret" $secret --project ResourceBooking.Api
Remove-Variable secret,bytes,rng
```

`Jwt:Secret` не має бути у `appsettings.json`, коді, Git або скриншотах. Для Staging/Production передавайте `ConnectionStrings__DefaultConnection` та `Jwt__Secret` через захищені змінні середовища. `Jwt:Issuer` = `ResourceBooking`, `Jwt:ExpiryMinutes` = `15`; зміна ключа робить попередні access JWT недійсними. Без секрету нормальний запуск API має завершитися помилкою валідації налаштувань.

```powershell
dotnet restore
dotnet build
dotnet dev-certs https --trust
```

У **Tools → NuGet Package Manager → Package Manager Console** Visual Studio:

```powershell
Update-Database -Project ResourceBooking.Infrastructure -StartupProject ResourceBooking.Api -Context AppDbContext
```

Альтернатива, якщо встановлено `dotnet-ef` 9.x:

```powershell
dotnet ef database update --project ResourceBooking.Infrastructure --startup-project ResourceBooking.Api --context AppDbContext
```

Потім у звичайному терміналі:

```powershell
dotnet run --project ResourceBooking.Api --launch-profile https
```

Відкрийте https://localhost:7140/swagger. У Development Swagger показує кнопку Authorize. Паролі й токени передавайте лише через HTTPS. Якщо раніше використовували іншу назву БД, не змінюйте її без потреби.

## 2. Практична №14 — реєстрація та пароль

У Swagger розгорніть `POST /auth/register` → Try it out. Введіть демонстраційні дані:

```json
{
  "username": "Stage5 Client",
  "email": "stage5-client@example.test",
  "password": "DemoPassword123"
}
```

Натисніть Execute. Очікується **201 Created**, відповідь з `id`, `username`, `email`, `role` = `client`, без пароля або хешу. Запам’ятайте ID нового користувача для створення власних бронювань. Для керування ресурсами потрібна роль manager або admin (етап 6). Повторний запит — 409. Невалідний email або пароль `weak` — 400. Пароль: 8–72 символи, латинські літери та цифри, щонайменше одна велика, мала літера та цифра (правило практичної №14). Поле `role` в запиті ігнорується, роль завжди `client`.

У MySQL Workbench (виберіть свою базу замість `resourcebooking_dev`, якщо інша):

```sql
USE resourcebooking_dev;
SELECT Id, Username, Email, Role,
       CASE WHEN PasswordHash IS NULL THEN 'No password' ELSE 'BCrypt hash' END AS Credential,
       CHAR_LENGTH(PasswordHash) AS HashLength
FROM Users;
```

Для нового акаунта `HashLength` = 60. BCrypt сам створює salt; work factor 12. Облікові записи без паролів мають `PasswordHash = NULL`: такі користувачі не можуть входити, але зв’язки з ресурсами та бронюваннями збережені. Не намагайтеся встановити пароль через звичайний SQL у відкритому вигляді; для демонстрації зареєструйте нового користувача. Механізм безпечного відновлення пароля для старих облікових записів не є вимогою етапу 5.

## 3. Практична №15 — JWT access token

1. Виконайте `POST /auth/login` із JSON:

```json
{
  "email": "stage5-client@example.test",
  "password": "DemoPassword123"
}
```

Очікується 200 та JSON `accessToken`, `refreshToken`, `expiresIn` = 900. Збережіть першу пару локально як A1/R1; не публікуйте значення. Невідомий email та неправильний пароль дають 401 з однаковим повідомленням. Відповіді з токенами мають `Cache-Control: no-store`.

2. Без авторизації виконайте `GET /auth/me` та `GET /api/bookings`: очікується 401. `GET /api/resources` доступний без входу.
3. У верхній частині Swagger натисніть Authorize, вставте **тільки accessToken A1**, без `Bearer `, натисніть Authorize → Close. Повторіть `GET /auth/me` і `GET /api/bookings`: очікується 200. Refresh token не підходить як Bearer.
4. Для перевірки `exp` зупиніть API, тимчасово запустіть з коротшим терміном (ключ не змінюйте):

```powershell
dotnet run --project ResourceBooking.Api --launch-profile https -- --Jwt:ExpiryMinutes=1
```

Виконайте новий login, дочекайтеся понад хвилини, перевірте 401 на `/auth/me`, потім оновіть пару через `/auth/refresh` — новий access має працювати. Для решти демонстрації поверніться до звичайного запуску. Старі JWT мають власний строк дії, зміна налаштування впливає лише на нові токени.

JWT містить `sub` (ID), `email`, `role`, `jti`, `iss`, `nbf`, `exp`; він підписаний HS256, а не зашифрований. Middleware перевіряє підпис, алгоритм, issuer, час дії та наявність `exp`, `ClockSkew = 0`. На етапі 6 додано перевірку існування акаунта та відповідності ролі в БД. Audience не перевіряється, (використовується один API з окремим ключем підпису). `[Authorize]` вимагає валідний JWT, а Swagger-фільтр лише документує цю вимогу.

## 4. Практична №16 — refresh та logout

У Swagger виконайте `POST /auth/refresh` (Bearer не обов’язковий):

```json
{
  "refreshToken": "PASTE_REFRESH_TOKEN_R1"
}
```

Очікується 200 і нова пара A2/R2. Повторіть запит із R1: 401. У кнопці Authorize замініть A1 на A2, перевірте `GET /auth/me` (200).

Тепер `POST /auth/logout` з Bearer A2 і тілом:

```json
{
  "refreshToken": "PASTE_REFRESH_TOKEN_R2"
}
```

Очікується 204. Повторний logout — 204. `POST /auth/refresh` з R2 — 401. `GET /auth/me` з A2 ще може повернути 200, поки не минув строк дії JWT. Маршрут logout відкликає refresh token, а не вже виданий access token. На клієнті потрібно видалити обидва токени (у Swagger Authorize → Logout). Окремий вхід в іншому сеансі залишається чинним. Без Bearer logout повертає 401; чужий refresh token не відкликається.

Перевірка БД без показу сирого токена:

```sql
SELECT Id, UserId, CHAR_LENGTH(TokenHash) AS HashLength,
       CreatedAt, ExpiresAt, IsRevoked
FROM RefreshTokens
ORDER BY Id;
```

У таблиці тільки SHA-256 хеші довжиною 64; `IsRevoked = 1` після ротації та logout. Сирий refresh token — 32 випадкові байти у Base64; строк дії 30 днів. Одноразова ротація створює новий запис і відкликає старий за один `SaveChangesAsync`. `IsRevoked` позначено concurrency token: два паралельні запити не можуть обидва успішно оновити старий запис. Прострочені/відкликані записи не видаляються автоматично.

## 5. Маршрути API

| Метод і шлях | Доступ | Очікуваний результат |
|---|---|---|
| POST `/auth/register` | Публічний | 201 / 400 / 409 |
| POST `/auth/login` | Публічний | 200 / 400 / 401 |
| GET `/auth/me` | Bearer | 200 / 401 |
| POST `/auth/refresh` | Refresh token у JSON | 200 / 400 / 401 |
| POST `/auth/logout` | Bearer + refresh token у JSON | 204 / 400 / 401 |
| GET `/api/resources` та читання фото/ціни | Публічний | 200 / 404 |
| POST/PUT/DELETE `/api/resources...` | Bearer | Код операції або 401 |
| Усі `/api/bookings...`, GET `/jobs/{id}` | Bearer | Код операції або 401 |
| GET `/health` | Публічний | 200 |

Для виконання CRUD у Swagger використовуйте валідний токен й існуючі `ownerId`, `userId`, `resourceId`. На захищених маршрутах перевіряється автентифікація користувача. Починаючи з етапу 6 також перевіряються роль та власник; див. [STAGE6.md](STAGE6.md).

## 6. Тести

Запустіть Docker Desktop (Linux containers) для тестової MySQL. Тести створюють окрему базу в контейнері, застосовують міграції та не використовують робочу БД. Тестовий JWT secret генерується випадково.

```powershell
dotnet test ResourceBooking.Tests/ResourceBooking.Tests.csproj
```

Інтеграційні тести автентифікації:

```powershell
dotnet test ResourceBooking.Tests/ResourceBooking.Tests.csproj --filter 'FullyQualifiedName~AuthTests'
```

Лише модульні тести (без Docker):

```powershell
dotnet test ResourceBooking.Tests/ResourceBooking.Tests.csproj --filter 'FullyQualifiedName~Unit'
```

Перевірки: реєстрація/валідація, унікальність email (у т.ч. конкурентна), BCrypt, роль за замовчуванням, 401 без токена/з невалідним підписом, issuer або exp, публічний каталог, refresh hash, ротація/повторне використання, конкурентний refresh, прострочений токен, logout, незалежні сеанси, заборона відкликання чужого refresh token. Тести CRUD, фото та фонового опрацювання використовують тестовий обліковий запис.


## 7. Файли та структура

- `Domain/Entities/User.cs` і `RefreshToken.cs` — модель.
- `Application/DTOs/AuthDtos.cs`, `Validation/PasswordAttribute.cs` — безпечні DTO і валідація.
- `Application/Services/AuthService.cs` — логіка, BCrypt, генерація refresh та SHA-256.
- `Infrastructure/Repositories/AuthRepository.cs` — запити MySQL, атомарна ротація і відкликання.
- `Infrastructure/Migrations/20261213200000_AddAuthentication*` — міграція і модель, оновлений snapshot.
- `Api/Auth` — генератор JWT, параметри, middleware; `Controllers/AuthController.cs` — маршрути.
- `Api/Configuration/BearerSecurityOperationFilter.cs` — Swagger.
- `Tests/Integration/AuthTests.cs` — перевірки; `Api/stage5.http` — приклади HTTP.

Папки наведено скорочено (фактичні назви проєктів починаються з `ResourceBooking.`).
