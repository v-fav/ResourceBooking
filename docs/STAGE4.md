# Етап 4. Фонове опрацювання задач, зовнішні інтеграції та оптимізація

Практичні роботи №8–11. У ResourceBooking реалізовано конфігурацію середовищ, фонове підтвердження бронювань, інтеграцію з API НБУ та оптимізацію SQL-запитів. Для захищених маршрутів використовується JWT (див. [Етап 5](STAGE5.md)).

## 1. Запуск звичайної бази

Відкрийте ResourceBooking.slnx або термінал у корені репозиторію. Потрібні .NET SDK 10, MySQL 8.0.18+ (для EXPLAIN ANALYZE), а для інтеграційних тестів — запущений Docker Desktop (Linux containers). Для доступу до MySQL використовується Pomelo / EF Core 9; у конфігурації DbContext вказано версію MySQL 8.0.36.

Якщо рядок підключення ще не задано, збережіть його через User Secrets:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Port=3306;Database=resourcebooking_dev;Uid=root;Pwd=YOUR_PASSWORD;" --project ResourceBooking.Api
```

```powershell
dotnet restore
dotnet build
```

У Package Manager Console Visual Studio виконайте:

```powershell
Update-Database -Project ResourceBooking.Infrastructure -StartupProject ResourceBooking.Api -Context AppDbContext
```

Або в звичайному PowerShell, якщо встановлено `dotnet-ef` 9.x:

```powershell
dotnet ef database update --project ResourceBooking.Infrastructure --startup-project ResourceBooking.Api --context AppDbContext
```

Для запуску API також потрібен секрет `Jwt:Secret`, налаштування якого описано в [STAGE5.md](STAGE5.md). Для вимірювань продуктивності використовується окрема база (розділ 5).

```powershell
dotnet run --project ResourceBooking.Api --launch-profile https
```

Swagger: https://localhost:7140/swagger. Для створення ресурсу зареєструйте користувача через `/auth/register`, надайте роль manager або admin за [STAGE6.md](STAGE6.md), отримайте access token через `/auth/login` і введіть його в Authorize. Для створення бронювання клієнт використовує власний ID, адміністратор — ID наявного користувача. Беріть реальні ID з відповідей, не припускайте, що вони рівні 1.

## 2. Практична №8 — конфігурація

`DatabaseOptions` читає ConnectionStrings, `OpenApiOptions` читає OpenApi. `ValidateOnStart()` відхиляє відсутній рядок підключення, порожню назву або версію документа. `AppDbContext` отримує рядок через `IOptions<DatabaseOptions>`, а Swagger — через `IConfigureOptions<SwaggerGenOptions>`. JSON містить лише несекретні параметри. User secrets — лише для Development; середовища Staging і Production отримують рядок підключення зі змінної середовища. Секрети не записуються в Git.

| Середовище | Фото, MiB | Swagger |
|---|---:|---|
| Development | 10 | Так |
| Staging | 7 | Ні |
| Production | 5 | Ні |

Для демонстрації пріоритету змінної над JSON зупиніть API (Ctrl+C):

```powershell
$env:OpenApi__Title = 'ResourceBooking — demo'
dotnet run --project ResourceBooking.Api --launch-profile https
```

Перевірте заголовок Swagger. Зупиніть API, видаліть змінну:

```powershell
Remove-Item Env:OpenApi__Title
```

Для демонстрації валідації встановіть непорожній, але пробільний заголовок; запуск має завершитися помилкою OptionsValidationException. Після цього знову видаліть змінну.

```powershell
$env:OpenApi__Title = ' '
dotnet run --project ResourceBooking.Api --launch-profile https
Remove-Item Env:OpenApi__Title
```

У Production передайте `ConnectionStrings__DefaultConnection` та `Jwt__Secret` через захищені змінні середовища хоста/систему секретів. Для локального показу іншого середовища (в окремому терміналі):

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Staging'
# Перед запуском задайте ConnectionStrings__DefaultConnection та Jwt__Secret через захищену конфігурацію.
dotnet run --project ResourceBooking.Api --no-launch-profile --urls https://localhost:7140
```

Після Ctrl+C очистіть тимчасові змінні `ConnectionStrings__DefaultConnection`, `Jwt__Secret` і `ASPNETCORE_ENVIRONMENT`. Для Production порядок аналогічний. У Development launch profile сам задає середовище.

## 3. Практична №9 — фонові задачі

Авторизований POST `/api/bookings` зберігає бронювання, перевіряючи період та зайнятість, потім ставить підтвердження в обмежений `Channel` (100 елементів) і відразу повертає 201 Created. Тіло відповіді — `CreateBookingResponse`:

```json
{
  "booking": { "id": 1, "resourceId": 1, "resourceName": "Meeting room", "userId": 2, "username": "Client", "startTime": "2027-01-10T10:00:00Z", "endTime": "2027-01-10T12:00:00Z", "status": "Pending", "createdAt": "2026-12-07T20:00:00Z" },
  "jobId": "00000000-0000-0000-0000-000000000001"
}
```

Це приклад, а не реальні ID/час. Створіть бронювання на вільний проміжок, скопіюйте `jobId`, виконайте GET `/jobs/{id}`. Стан: `pending` → `processing` → `done`. Надсилання імітується двосекундною затримкою й записом у лог; листи не надсилаються. Стан job не змінює бізнес-статус бронювання Pending. Невідомий GUID — 404 Problem Details. Location в 201 веде на саме бронювання.

Перевірка failed: зупиніть API, встановіть `$env:BookingConfirmation__SimulateFailure = 'true'` і запустіть його. Створіть нове бронювання на вільний час; після обробки GET job має показати `failed`, а бронювання залишиться в БД. Видаліть змінну після зупинки. Тест `Worker_ContinuesAfterOneFailedJob` перевіряє, що наступний елемент виконується після помилки першого без реальної затримки. Тест з керованим sender доводить, що 201 приходить до завершення надсилання.

Черга й статуси in-memory, після перезапуску втрачаються, повторних спроб і зовнішнього брокера немає. Якщо черга заповнена, бронювання збережене, job отримує failed, HTTP не чекає. Статуси накопичуються до перезапуску застосунку.

## 4. Практична №10 — зовнішнє API НБУ

Контракт: отримати офіційний курс гривні за кодом валюти (UAH за одиницю валюти), дату курсу, розрахувати довідкову ціну ресурсу за годину. Ціни у проєкті вважаються гривневими; це рішення для предметної області, не здійснення платежу. Бронювання не залежить від доступності НБУ. `Application` має малий `IExchangeRateProvider` та власний DTO, `Infrastructure` — typed HttpClient із `IHttpClientFactory`. Публічний API НБУ не потребує ключа.

- Base URL: `https://bank.gov.ua/NBUStatService/v1/statdirectory/`.
- `GET exchangenew?json&valcode=USD`; параметр кодується через `Uri.EscapeDataString`.
- Тайм-аут 5 с; успіх кешується 30 хв, порожній масив — 5 хв. Мережевий збій, тайм-аут, HTTP-помилка, невалідні JSON/курс повертають unavailable і не кешуються; скасування клієнта передається далі.
- Для UAH мережевий запит не потрібний. Дата курсу виводиться у відповіді, щоб не приховати вік даних. Курс не є банківською ціною купівлі/продажу.
- Секції `ExchangeRates` і параметри можна замінити через `ExchangeRates__BaseUrl`, `ExchangeRates__TimeoutSeconds`, `ExchangeRates__SuccessCacheMinutes`, `ExchangeRates__NegativeCacheMinutes`.

У Swagger: GET `/api/resources/{id}/price?currency=USD`, потім EUR та UAH. При успіху HTTP 200 містить `hourlyRateUah`, `convertedHourlyRate`, `uahPerUnit`, `rateDate`, `rateStatus: success`. При негативному результаті `notFound`, при тимчасовій помилці `unavailable`; конвертація null, гривнева ціна залишається. Некоректний код `US` — 400, відсутній ресурс — 404.

Для демонстрації тимчасової відмови зупиніть API, встановіть `$env:ExchangeRates__BaseUrl = 'https://localhost:1/'`, запустіть API, повторіть USD. Очікується `unavailable`. Після зупинки видаліть змінну. Автоматизовані тести замінюють мережу HttpMessageHandler і провайдера, реальних викликів НБУ не роблять.

Документація НБУ: https://bank.gov.ua/admin_uploads/article/Instr_API_KURS_VAL_Full_eng.pdf (endpoint та поля відповіді).

## 5. Практична №11 — оптимізація SQL-запитів

Міграція `AddBookingSearchIndex` створює складений індекс `(ResourceId, Status, StartTime, Id)`. Для експерименту використовується окрема база `resourcebooking_perf`. Генератор даних працює в Development, перевіряє назву бази та порожні таблиці, створює 100 000 бронювань (2 000 зі статусом Confirmed) пакетами по 1000.

Якщо тестова база вже містить дані, повторно запускати генератор не потрібно. Для порожньої тестової бази порядок такий:

1. У MySQL Workbench створити базу:

```sql
CREATE DATABASE IF NOT EXISTS resourcebooking_perf CHARACTER SET utf8mb4;
```

2. У PowerShell у корені проєкту тимчасово вказати підключення до тестової бази, застосувати всі міграції та запустити генератор:

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ConnectionStrings__DefaultConnection = 'Server=localhost;Port=3306;Database=resourcebooking_perf;Uid=root;Pwd=YOUR_PASSWORD;'
dotnet ef database update --project ResourceBooking.Infrastructure --startup-project ResourceBooking.Api --context AppDbContext
dotnet run --project ResourceBooking.Api --no-launch-profile -- --seed-performance
```

Потрібен `dotnet-ef` версії 9.x та налаштований секрет JWT. Використання всіх міграцій забезпечує наявність актуальних полів сутностей, зокрема `PasswordHash`.

3. У MySQL Workbench вимкнути лише новий індекс у тестовій базі:

```sql
USE resourcebooking_perf;
ALTER TABLE Bookings ALTER INDEX IX_Bookings_ResourceId_Status_StartTime_Id INVISIBLE;
SET SESSION optimizer_switch = 'use_invisible_indexes=off';
```

4. Виконати `docs/stage4-performance.sql`, порівнюючи плани виконання і час запитів SELECT та COUNT. Увімкнути індекс і повторити запити на тому самому наборі даних:

```sql
ALTER TABLE Bookings ALTER INDEX IX_Bookings_ResourceId_Status_StartTime_Id VISIBLE;
```

Результати вимірювань наведено в [stage4-performance-results.md](stage4-performance-results.md): час SELECT скоротився з 269 до 4,24 мс, COUNT — з 266 до 0,85 мс.

5. Повернутися до основної бази, видаливши тимчасові змінні середовища:

```powershell
Remove-Item Env:ConnectionStrings__DefaultConnection
Remove-Item Env:ASPNETCORE_ENVIRONMENT
```

Списки ресурсів і бронювань проєктуються в DTO через `Select` на стороні БД з `AsNoTracking()`. Кількість бронювань ресурсу обчислюється в SQL без завантаження всієї колекції. Максимальний розмір сторінки — 100 записів. Складений індекс прискорює пошук за ресурсом, статусом і діапазоном часу.

## 6. Тестування

```powershell
# Без Docker: конфігурація, черга, HTTP-клієнт із заглушкою, модульні тести сервісів
dotnet test ResourceBooking.Tests/ResourceBooking.Tests.csproj --filter 'FullyQualifiedName~Unit'
# З Docker Desktop: усі тести включно з MySQL Testcontainers
dotnet test ResourceBooking.Tests/ResourceBooking.Tests.csproj
```

Інтеграційна фабрика передає окремий рядок підключення, випадковий пароль тестового контейнера, фейковий провайдер валют, ліміт фото 5 МіБ та нульову затримку для звичайних тестів. Тести не повинні працювати з основною БД. Перевіряють стан БД, швидку відповідь при незавершеній задачі, 404 для невідомого job, валютні сценарії, проєкцію та пагінацію.