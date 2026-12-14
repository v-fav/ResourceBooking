# Етап 6. Авторизація та захист від типових атак

Практичні роботи №17–20. Використовуються наявні сутності `User`, `Resource`, `Booking` та JWT з етапу 5. Нові таблиці не потрібні: роль зберігається в `Users.Role`, власник ресурсу — у `Resources.OwnerId`, замовник — у `Bookings.UserId`. У системі один користувач має одну роль. Приклади EventHub із методичних матеріалів адаптовано до моделі ResourceBooking.

## 1. Запуск

Запустити MySQL, відкрити `ResourceBooking.slnx`, налаштувати рядок підключення та JWT secret за [README](../README.md). Якщо база вже використовувалась на етапі 5, зберегти наявні налаштування і дані. Для чистої бази застосувати всі міграції. У PowerShell:

```powershell
dotnet build
dotnet dev-certs https --trust
dotnet run --project ResourceBooking.Api --launch-profile https
```

Swagger: https://localhost:7140/swagger. HTTP: http://localhost:5162. Не передавати пароль або токени через HTTP.

## 2. Практична №17 — рольова модель та власність

| Операція | admin | manager | client |
|---|---|---|---|
| Перегляд каталогу, фото, цін і HTML-картки | Так | Так | Так |
| Створення ресурсу | Для наявного користувача | Тільки для себе | Ні |
| Редагування, видалення ресурсу та фото | Усі | Власні | Ні |
| Перегляд бронювань | Усі | На власні ресурси | Власні |
| Створення бронювання | Для наявного користувача | Ні | Тільки для себе |
| Оновлення бронювання | Усі поля | Статус бронювання власного ресурсу | Скасування свого без зміни інших полів |
| Видалення бронювання | Так | Ні | Ні |
| Перегляд стану фонової задачі | Усі | Свої, якщо є | Свої |
| Надання / відкликання ролі manager | Так | Ні | Ні |

Policies `ManageResources` та `ManageUsers` визначають потрібні ролі, методи `CanManage` та `CanRead` перевіряють власність. `sub` береться з перевіреного JWT, а не з тіла запиту. Перед записом фото перевіряється власник. Менеджер не може змінити власника або перенести бронювання на інший ресурс. Для списку бронювань обмеження накладається у SQL до `Count`, `Skip` та `Take`; параметр області доступу перезаписується сервером незалежно від query string.

### Підготовка облікових записів

1. Через `POST /auth/register` створити чотири акаунти: `stage6-admin@example.test`, `stage6-manager@example.test`, `stage6-other@example.test`, `stage6-client@example.test`. Для кожного використати власний навчальний пароль, що відповідає вимогам реєстрації. Наприклад, JSON (замінити пароль локально):

```json
{
  "username": "Stage6 Admin",
  "email": "stage6-admin@example.test",
  "password": "YOUR_DEMO_PASSWORD"
}
```

2. У MySQL Workbench вибрати робочу базу (наприклад, `resourcebooking_dev`). Першого адміністратора призначає оператор БД, а не публічний endpoint:

```sql
UPDATE Users SET Role = 'admin'
WHERE Email = 'stage6-admin@example.test' AND PasswordHash IS NOT NULL;
SELECT Id, Username, Email, Role FROM Users
WHERE Email LIKE 'stage6-%@example.test';
```

3. Через `POST /auth/login` увійти адміністратором. У Swagger натиснути **Authorize**, вставити лише `accessToken`, без слова Bearer. Виконати `PUT /api/users/{id}/manager` з ID менеджера, потім з ID іншого менеджера. Очікується 204. Повторне призначення також 204. `GET /auth/me` показує роль поточного користувача.
4. Для зміни користувача натиснути Authorize → Logout, виконати login іншого акаунта, вставити його новий access token. Для нової ролі потрібен новий login або refresh. При відкликанні manager (`DELETE /api/users/{id}/manager`) роль стає client, чинні refresh tokens відкликаються. JWT перевіряється також за актуальною роллю і наявністю акаунта в БД: коли роль у токені не збігається з роллю у БД, відповідь 401. Це не повний blacklist access tokens: якщо роль повернути до попередньої до завершення строку JWT, старий JWT із тією ж роллю може знову відповідати перевірці.

### Перевірка 401, 403, власності

- Без токена `GET /api/bookings` → 401; з токеном client → 200 (тільки власні записи).
- Увійти як client, спробувати `POST /api/resources` з валідним тілом → 403.
- Увійти як manager. `POST /api/resources` з `ownerId` свого акаунта → 201. Зберегти `id` ресурсу. З чужим `ownerId` → 403.

```json
{
  "name": "Stage6 room",
  "type": "Room",
  "description": "Meeting room",
  "photoUrl": null,
  "hourlyRate": 250,
  "ownerId": 1
}
```

Замість 1 підставити реальний ID менеджера. `PUT /api/resources/{id}` зі своїм ресурсом → 204, той самий запит під іншим менеджером → 403. Так само чужий менеджер не може видаляти ресурс або завантажувати/видаляти фото. Адміністратор має доступ до всіх ресурсів.

- Увійти як client. Створити бронювання (`POST /api/bookings`) із реальними ID свого акаунта та ресурсу, вільним проміжком часу. Очікується 201 та `booking`, `jobId`.

```json
{
  "resourceId": 1,
  "userId": 2,
  "startTime": "2027-02-01T10:00:00Z",
  "endTime": "2027-02-01T12:00:00Z"
}
```

Підставити наявні ID. Спроба створення від чужого `userId` → 403. Під client `PUT /api/bookings/{id}` із тими ж ID і датами, `status: "Confirmed"` → 403. Під менеджером-власником ресурсу той самий запит → 204; під іншим менеджером → 403. Клієнт може скасувати власне бронювання, встановивши `status: "Cancelled"` з тими самими датами та ID. Список бронювань перевірити з різними токенами; для чужого ID `GET /api/bookings/{id}` або `GET /jobs/{jobId}` повертає 403. `GET /api/resources` залишається публічним.

## 3. Практична №18 — SQL Injection та XSS

Пошук реалізовано в `ResourceRepository.GetPagedAsync` за допомогою EF Core: `query.Where(r => r.Name.Contains(search))`. Значення пошуку передається окремо від структури SQL. Сортування вибирається з фіксованого переліку, а не вставляється у SQL. Вразливих HTTP-маршрутів із конкатенацією SQL немає.

Для перевірки створити ресурс з назвою `O'Brien room` та інший ресурс. Запит `GET /api/resources?search=O%27Brien` повертає перший ресурс. `GET /api/resources?search=%27%20OR%201%3D1%20--` не повинен повертати всі записи: це звичайний текст пошуку.

У JSON та БД опис зберігається як звичайний текст. Для HTML-картки `GET /api/resources/{id}/card` назва й опис кодуються через `HtmlEncoder.Default.Encode`. Додано CSP `default-src 'none'`, щоб картка не виконувала скрипти та не завантажувала сторонні ресурси. Для перевірки у своєму тестовому ресурсі вказати опис `<img src=x onerror=alert('XSS')>`. Відкрити картку у браузері: рядок має відобразитися текстом, без виконання JavaScript. У JSON опис залишається початковим. На стороні майбутнього клієнта використовувати `textContent`, не вставляти дані API через `innerHTML`; URL з даних потрібно перевіряти перед використанням у посиланнях. Навмисно вразливий навчальний endpoint не додається до основного API.

## 4. Практична №19 — CSRF

У ResourceBooking немає cookie-based автентифікації, форм входу на сервері або автоматичної передачі JWT браузером. Access token передається явно в `Authorization: Bearer`, refresh token — у JSON. Стороння HTML-форма не може додати валідний Bearer token. Тому antiforgery token для поточного API не потрібен. CORS не замінює автентифікацію і не є загальним захистом від CSRF. Якщо в майбутньому використовуватимуться auth cookies, необхідно окремо впровадити CSRF-захист. XSS залишається ризиком для клієнтського застосунку, якщо той небезпечно виводить дані або зберігає токени.

Перевірка: надіслати POST на `/api/bookings` без Bearer (можна з довільною Cookie або навіть із локальним access token у Cookie). Очікується 401, новий запис у БД не створюється. Той самий валідний JSON із Bearer клієнта та його ID → 201. Приклад є в `stage6.http`.

## 5. Практична №20 — CORS, HTTPS та заголовки

CORS policy `Frontend` дозволяє точні origins із конфігурації, методи GET, POST, PUT, DELETE, OPTIONS і заголовки Authorization та Content-Type. Credentials не дозволені. Для Development задано `http://localhost:3000`, для інших середовищ список за замовчуванням порожній. Налаштування production: `Cors__AllowedOrigins__0=https://frontend.example.com` (замінити на реальний origin без кінцевого `/`). `UseCors` розташовано після `UseRouting` та перед `UseAuthentication` і `UseAuthorization`.

### Перевірка браузером

З кореня проєкту відкрити два термінали (потрібен Python):

```powershell
python -m http.server 3000 --bind 127.0.0.1 --directory docs/stage6-browser
```

```powershell
python -m http.server 3001 --bind 127.0.0.1 --directory docs/stage6-browser
```

Відкрити http://localhost:3000 і http://localhost:3001, натиснути «Каталог» на кожній сторінці. На 3000 відповідь читається, на 3001 браузер блокує її. Для preflight натиснути «Мої бронювання» після локального введення access token. На дозволеному origin у DevTools → Network знайти OPTIONS і наступний GET; на недозволеному — CORS-помилку. Сам статус OPTIONS 204 не є доказом дозволу: перевірити `Access-Control-Allow-Origin`. Не зберігати токени у файлі або скриншотах.

### HTTPS і заголовки

У профілі https API слухає HTTPS 7140 і HTTP 5162. У PowerShell:

```powershell
curl.exe -i http://localhost:5162/health?probe=1
curl.exe -i https://localhost:7140/health
curl.exe -i https://localhost:7140/missing
```

Очікуються 307 з `Location: https://localhost:7140/health?probe=1`, 200 та 404. Заголовки `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: strict-origin-when-cross-origin` додаються до відповідей, у тому числі помилок. HSTS із max-age 30 днів використовується поза Development; localhost за замовчуванням виключений. Для Production необхідний справжній TLS-сертифікат і налаштування HTTPS хоста.

## 6. Тестування

Запустити Docker Desktop (Linux containers), потім:

```powershell
dotnet test ResourceBooking.Tests/ResourceBooking.Tests.csproj --filter "FullyQualifiedName~Stage6Tests"
dotnet test ResourceBooking.Tests/ResourceBooking.Tests.csproj
```

`Stage6Tests` перевіряє ролі, власність, підміну ID, фільтрацію до пагінації, заборону зміни фото, роль менеджера, старі JWT, SQL-пошук, HTML-кодування, CORS, заголовки, HTTP redirect та відсутність cookie-автентифікації. Тести попередніх CRUD використовують тестового адміністратора. Браузерні перевірки виконуються окремо, оскільки HTTP-клієнт не застосовує браузерну політику CORS.

Для демонстрації підготувати результати 401/403/201/204, перевірки власного та чужого ресурсу, SQL-пошуку, картки з текстом HTML, CORS preflight, HTTPS redirect, заголовків та результату `dotnet test`. Значення паролів і токенів не показувати.
