# Етап 4. Фонове опрацювання задач, зовнішні інтеграції та оптимізація

Реалізація практичних №8–11 для ResourceBooking. MySQL та попередні шари збережено; JWT та авторизацію наступних етапів не додано.

## 1. Запуск звичайної бази

Відкрийте ResourceBooking.slnx або термінал у корені репозиторію. Потрібні .NET SDK 10, MySQL 8.0.18+ (для EXPLAIN ANALYZE), а для інтеграційних тестів — запущений Docker Desktop (Linux containers). Зберігається поточний Pomelo / EF Core 9, який підтримує наявний проєкт на .NET 10; налаштовано сумісний сервер MySQL 8.0.36 замість автоматичного визначення версії під час створення кожного DbContext.

Якщо старий локальний user secret уже є, не створюйте його повторно: UserSecretsId залишився незмінним. Інакше один раз задайте власний пароль:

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

Якщо потрібна перевірка продуктивності до міграції, див. розділ 5: він використовує окрему базу, тому звичайну базу можна оновити одразу.

```powershell
dotnet run --project ResourceBooking.Api --launch-profile https
```

Swagger: https://localhost:7140/swagger. Якщо база порожня, використайте попередній `docs/stage3-demo-data.sql` і створіть ресурс у Swagger. Беріть реальні ID з відповідей, не припускайте, що вони рівні 1.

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

У Production передайте `ConnectionStrings__DefaultConnection` через захищені змінні середовища хоста/систему секретів. Для локального показу іншого середовища (в окремому терміналі):

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Staging'
# Введення пароля без відображення у PowerShell 7:
# $env:ConnectionStrings__DefaultConnection = Read-Host 'Full MySQL connection string' -MaskInput
# У Windows PowerShell 5.1 можна використати Get-Credential / SecureString або власну захищену конфігурацію.
dotnet run --project ResourceBooking.Api --no-launch-profile --urls https://localhost:7140
```

Перед запуском Staging потрібно дійсно встановити секрет; після Ctrl+C очистіть тимчасові змінні `ConnectionStrings__DefaultConnection` і `ASPNETCORE_ENVIRONMENT`. Для Production порядок аналогічний. У Development launch profile сам задає середовище.

## 3. Практична №9 — фонові задачі

POST `/api/bookings` зберігає бронювання, як раніше, перевіряючи період та зайнятість, потім ставить підтвердження в обмежений `Channel` (100 елементів) і відразу повертає 201 Created. Тепер тіло відповіді — `CreateBookingResponse`:

```json
{
  "booking": { "id": 1, "resourceId": 1, "resourceName": "Meeting room", "userId": 2, "username": "Client", "startTime": "2027-01-10T10:00:00Z", "endTime": "2027-01-10T12:00:00Z", "status": "Pending", "createdAt": "2026-12-07T20:00:00Z" },
  "jobId": "00000000-0000-0000-0000-000000000001"
}
```

Це приклад, а не реальні ID/час. Створіть бронювання на вільний проміжок, скопіюйте `jobId`, виконайте GET `/jobs/{id}`. Стан: `pending` → `processing` → `done`. Надсилання імітується двосекундною затримкою й записом у лог; листи не надсилаються. Стан job не змінює бізнес-статус бронювання Pending. Невідомий GUID — 404 Problem Details. GET бронювань не змінено. Location в 201 веде на саме бронювання.

Перевірка failed: зупиніть API, встановіть `$env:BookingConfirmation__SimulateFailure = 'true'` і запустіть його. Створіть нове бронювання на вільний час; після обробки GET job має показати `failed`, а бронювання залишиться в БД. Видаліть змінну після зупинки. Тест `Worker_ContinuesAfterOneFailedJob` перевіряє, що наступний елемент виконується після помилки першого без реальної затримки. Тест з керованим sender доводить, що 201 приходить до завершення надсилання.

Черга й статуси in-memory, після перезапуску втрачаються, повторних спроб і зовнішнього брокера немає. Якщо черга заповнена, бронювання збережене, job отримує failed, HTTP не чекає. Це навчальне рішення для одного процесу, не гарантія доставки. Статуси накопичуються до перезапуску; для production слід додати обмеження/очищення й стійке сховище.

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

## 5. Практична №11 — вимірювання індексу

У звичайному застосунку додано EF-міграцію `AddBookingSearchIndex` з індексом `(ResourceId, Status, StartTime, Id)`. Для вимірювання використовуйте **окрему** базу `resourcebooking_perf`, ніколи не відкочуйте міграції на основній базі. Seeder працює лише у Development, перевіряє назву БД і порожні таблиці, додає 100 000 бронювань пакетами по 1000, без зовнішнього API.

1. У MySQL Workbench створіть окрему порожню БД `CREATE DATABASE resourcebooking_perf CHARACTER SET utf8mb4;`. Потрібні права створення таблиць і індексів. Не видаляйте існуючу базу без перевірки.
2. Зупиніть API. У PowerShell з кореня проєкту тимчасово задайте **рядок саме benchmark-бази**, а не робочої:

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
# Підставте власний пароль локально, не копіюйте рядок з паролем у Git або звіт.
$env:ConnectionStrings__DefaultConnection = 'Server=localhost;Port=3306;Database=resourcebooking_perf;Uid=root;Pwd=YOUR_PASSWORD;'
dotnet ef database update 20261207161100_AddResourcePhoto --project ResourceBooking.Infrastructure --startup-project ResourceBooking.Api --context AppDbContext
dotnet run --project ResourceBooking.Api --no-launch-profile -- --seed-performance
```

Якщо `dotnet ef` не встановлено: `dotnet tool install --global dotnet-ef --version 9.0.0` (якщо вже є сумісна версія 9.x, перевстановлення не потрібне). Можна використати Package Manager Console з `Update-Database -Migration 20261207161100_AddResourcePhoto ...`, але змінна має бути доступною саме цьому процесу; CLI простіший.

3. У Workbench виконайте `docs/stage4-performance.sql` (USE resourcebooking_perf). Зафіксуйте план, ключ, фактичні rows/loops і час EXPLAIN ANALYZE. Повторіть 3–5 разів і вкажіть медіану. `ANALYZE TABLE` оновлює статистику. До міграції новий індекс не має існувати.
4. У тому самому PowerShell, поки рядок benchmark-бази встановлений:

```powershell
dotnet ef database update --project ResourceBooking.Infrastructure --startup-project ResourceBooking.Api --context AppDbContext
```

5. Повторіть той самий `stage4-performance.sql`; заповніть `docs/stage4-performance-results.md` реальними вимірюваннями. Новий індекс передбачає рівність ResourceId, Status, далі діапазон StartTime та стабільне сортування Id. Планувальник сам обирає шлях; порівнюйте фактичні рядки й час, не гарантуйте фіксоване прискорення. Для перевірки API на benchmark-базі запустіть його з установленою змінною і відкрийте `/api/bookings?resourceId=1&status=Confirmed&dateFrom=2027-01-01&dateTo=2027-06-01&sortBy=startTime&order=asc&page=1&pageSize=20` (замініть 1 фактичним ID, який надрукував seeder).
6. Після демонстрації зупиніть API і поверніться до основної бази:

```powershell
Remove-Item Env:ConnectionStrings__DefaultConnection
Remove-Item Env:ASPNETCORE_ENVIRONMENT
```

Звичайна база знову використовує user secrets Development. Benchmark-дані не потрапляють до Git. Якщо потрібно повторити seed, використовуйте нову порожню benchmark-базу з тією самою назвою тільки після ручної перевірки, що це справді тестова база.

Оптимізація коду: обидві колекції проектуються в DTO через Select на стороні БД, `AsNoTracking()` збережено. Замість завантаження всіх Bookings ресурсів список отримує `Bookings.Count` в SQL. Пагінація залишається обмеженою 100. Детальні маршрути та перевірка конфліктів використовують наявне завантаження зв'язків.

## 6. Тести та захист

```powershell
# Без Docker: конфігурація, черга, HTTP-клієнт із заглушкою, попередній модульний тест
dotnet test ResourceBooking.Tests/ResourceBooking.Tests.csproj --filter 'FullyQualifiedName~Unit'
# З Docker Desktop: усі тести включно з MySQL Testcontainers
dotnet test ResourceBooking.Tests/ResourceBooking.Tests.csproj
```

Інтеграційна фабрика передає окремий рядок підключення, випадковий пароль тестового контейнера, фейковий провайдер валют, ліміт фото 5 MiB для сумісності з попередніми сценаріями та нульову затримку для звичайних тестів. Тести не повинні працювати з основною БД. Перевіряють стан БД, швидку відповідь при незавершеній задачі, 404 для невідомого job, валютні сценарії, проєкцію та пагінацію.