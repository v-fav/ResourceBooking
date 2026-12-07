# ResourceBooking

## Опис проєкту

ResourceBooking — клієнт-серверний застосунок для бронювання ресурсів на визначений час. Система призначена для керування ресурсами та бронюваннями користувачів.

Проєкт розробляється в межах дисципліни «Розробка клієнт-серверних застосунків».

## Технології

- C# та .NET 10
- ASP.NET Core Web API
- Entity Framework Core
- MySQL
- Pomelo.EntityFrameworkCore.MySql
- Git

## Архітектура проєкту

Проєкт побудований за принципами Clean Architecture та складається з чотирьох шарів:

- **ResourceBooking.Domain** — доменні сутності.
- **ResourceBooking.Application** — інтерфейси репозиторіїв і сервісів.
- **ResourceBooking.Infrastructure** — робота з базою даних, конфігурації та реалізації репозиторіїв.
- **ResourceBooking.Api** — веб API та налаштування застосунку.

## Доменна модель

Реалізовано три основні сутності:

- **User** — користувач системи.
- **Resource** — ресурс, доступний для бронювання.
- **Booking** — бронювання ресурсу користувачем на певний період.

ER-діаграма знаходиться в папці `docs`.

## Вимоги

- .NET SDK 10
- MySQL Server
- Visual Studio або інше середовище розробки для .NET

## Запуск проєкту

**1. Створення бази даних:** у MySQL Workbench виконайте команду CREATE DATABASE resourcebooking_dev;

**2. Налаштування підключення:** у терміналі виконайте dotnet user-secrets init --project ResourceBooking.Api, а потім dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Port=3306;Database=resourcebooking_dev;Uid=root;Pwd=YOUR_PASSWORD;" --project ResourceBooking.Api

Замість `YOUR_PASSWORD` вкажіть пароль користувача MySQL.

**3. Встановлення залежностей:** dotnet restore

**4. Застосування міграцій:** у Package Manager Console Visual Studio виконайте Update-Database -Project ResourceBooking.Infrastructure -StartupProject ResourceBooking.Api -Context AppDbContext

**5. Запуск застосунку:** dotnet run --project ResourceBooking.Api

**6. Перевірка роботи:** відкрийте адресу `/health` на локальному порту, зазначеному в консолі. У разі успішного запуску застосунок повертає статус `Healthy`.

## Міграції бази даних

Для створення нової міграції використовуйте команду Add-Migration MigrationName -Project ResourceBooking.Infrastructure -StartupProject ResourceBooking.Api -Context AppDbContext

Для застосування міграцій використовуйте команду Update-Database -Project ResourceBooking.Infrastructure -StartupProject ResourceBooking.Api -Context AppDbContext

## Реалізовано на першому етапі

- Створено багатошарову структуру проєкту.
- Реалізовано три доменні сутності та їх конфігурації.
- Налаштовано підключення до MySQL через Entity Framework Core.
- Створено та застосовано міграції.
- Побудовано ER-діаграму.
- Реалізовано репозиторний і сервісний шари.
- Додано endpoint перевірки стану `/health`.
- Налаштовано засоби форматування та статичного аналізу коду.

## Реалізовано на другому етапі

- CRUD для ресурсів і бронювань; DTO замість повернення доменних сутностей.
- Пагінація, фільтрація, сортування та eager loading.
- Валідація запитів, HTTP-коди стану та Problem Details.

## Етап 3 — документування, тестування та робота з файлами

- Практична №5: Swashbuckle, OpenAPI v1, Swagger UI, XML-коментарі, схеми DTO та коди відповідей. Swagger увімкнено лише в Development. Старий `/openapi/v1.json` перенаправляє на нову специфікацію.
- Практична №6: xUnit, WebApplicationFactory, MySQL Testcontainers, незалежні дані для кожного сценарію, міграції в контейнері, перевірки HTTP/JSON/БД, один модульний тест Moq, конфігурація збору покриття. Для теми бронювання активний зайнятий слот означає 422, точний повтор активного бронювання тим самим користувачем — 409, скасоване бронювання не блокує слот. Перевірка виконується також під час оновлення активного бронювання.
- Практична №7: завантаження однієї актуальної фотографії ресурсу, перевірка розміру, розширення, MIME та сигнатури JPEG/PNG; випадкове ім'я; контрольована видача та видалення. У БД зберігається `PhotoFileName`, не бінарний файл. Міграція `AddResourcePhoto` додає nullable-стовпець довжиною 255. Старий `PhotoUrl` для зовнішніх посилань залишається; після завантаження `photoUrl` у відповіді вказує на контрольований API-маршрут. DELETE photo очищує обидва поля.
- Файли зберігаються локально в `ResourceBooking.Api/uploads/resources`, поза публічним wwwroot; їх отримують лише через GET photo. Це навчальна локальна реалізація практичної №7, не хмарне сховище.

### Запуск оновленого проєкту (Windows / Visual Studio)

1. Розпакуйте архів у нову папку. Відкрийте `ResourceBooking.slnx`. Потрібні .NET SDK 10 та MySQL, як і раніше. Перевірте `dotnet --version`.
2. Якщо використовуєте попередню базу, не видаляйте її. У цьому архіві збережено UserSecretsId, тому на тому самому ПК попередній секрет має залишитися доступним. Якщо його немає, виконайте наведене вище налаштування `dotnet user-secrets set ...`. Альтернатива — змінна середовища `ConnectionStrings__DefaultConnection`. Не записуйте пароль у репозиторій.
3. У терміналі з кореня рішення:

   ```powershell
   dotnet restore
   dotnet build
   dotnet dev-certs https --trust
   ```

4. У Package Manager Console Visual Studio застосуйте нову міграцію:

   ```powershell
   Update-Database -Project ResourceBooking.Infrastructure -StartupProject ResourceBooking.Api -Context AppDbContext
   ```

   Або, якщо встановлено dotnet-ef версії 9:

   ```powershell
   dotnet ef database update --project ResourceBooking.Infrastructure --startup-project ResourceBooking.Api --context AppDbContext
   ```

5. Запустіть API:

   ```powershell
   dotnet run --project ResourceBooking.Api --launch-profile https
   ```

6. Відкрийте https://localhost:7140/swagger та https://localhost:7140/swagger/v1/swagger.json. Якщо порт змінено, орієнтуйтеся на консоль. Перевірте `/health`.

### Дані для демонстрації

Для створення ресурсу потрібен наявний користувач-власник, а для бронювання — користувач-клієнт. Якщо таблиця Users порожня, у MySQL Workbench виконайте `docs/stage3-demo-data.sql` на своїй dev-базі (не на робочій БД). Використовуйте ідентифікатори, які повертає SELECT, а не припускайте, що вони дорівнюють 1.

1. У Swagger виконайте POST `/api/resources` з `name: Meeting room`, `type: Room`, `description: Demo resource`, `photoUrl: null`, `hourlyRate: 250` та фактичним `ownerId`. Очікується 201. Скопіюйте id ресурсу.
2. У POST `/api/resources/{id}/photo` виберіть id та PNG або JPEG у полі `photo`, натисніть Execute. Очікується 200 та `photoUrl` з API-маршрутом. Приклад зображення: `docs/demo-resource.png`.
3. GET `/api/resources/{id}/photo` має повернути зображення. GET `/api/resources/{id}` покаже посилання на фото.
4. Спробуйте завантажити TXT або файл понад 5 MiB: очікується 400 для запиту в межах жорсткого ліміту 12 MiB. Дуже великий HTTP-запит може відхилити сервер із 413.
5. DELETE `/api/resources/{id}/photo` має повернути 204; повторний GET photo — 404; повторний DELETE — 204. Невідомий id — 404.
6. Створіть бронювання для ресурсу й користувача-клієнта з часом завершення пізнішим за початковий. Повторіть той самий запит — 409. Використайте іншого користувача та той самий проміжок — 422. Після зміни першого бронювання на Cancelled слот доступний знову.

### Запуск тестів (практична №6–7)

Встановіть Docker Desktop і запустіть його в режимі Linux containers. Testcontainers сам створює тимчасовий MySQL 8.0, застосовує міграції та видаляє контейнер після тестів. На першому запуску Docker має завантажити образ mysql:8.0. Окремий тестовий каталог фотографій очищається між сценаріями. Робоча MySQL-база і її пароль для тестів не використовуються.

```powershell
dotnet test ResourceBooking.Tests/ResourceBooking.Tests.csproj
```

Для вимірювання інтеграційного покриття (без модульного тесту):

```powershell
dotnet test ResourceBooking.Tests/ResourceBooking.Tests.csproj --filter "FullyQualifiedName~Integration" --collect:"XPlat Code Coverage" --settings coverlet.runsettings
```

Звіт буде у `ResourceBooking.Tests/TestResults/.../coverage.cobertura.xml`. Вимога практичної — не менше 80% рядків; фактичне значення треба перевірити після запуску. Міграції та шаблонний WeatherForecast виключено з вимірювання, але основний код усіх чотирьох шарів враховується.

### Налаштування фотографій

`FileStorage:UploadPath` — відносний каталог усередині застосунку; `FileStorage:MaxFileSizeMb` — 1–5 MiB. Їх можна перевизначити змінними `FileStorage__UploadPath` та `FileStorage__MaxFileSizeMb`. Недопустимі налаштування блокують запуск. Файли і результати тестів виключено з Git.

### Сумісність та обмеження

Перейменування або видалення поля `BookingResponseDto.Status` зламало б клієнт, який читає `status`. Безпечніше додати нове необов'язкове поле, зберегти старе або випустити нову версію контракту. Наявні маршрути CRUD і назви JSON-полів збережено. Перевірка зайнятості слота не гарантує атомарності при паралельних запитах; це потребує транзакційного захисту в наступному розвитку проєкту. Перевірка сигнатури фото не є повним декодуванням зображення. БД та файлове сховище не мають спільної транзакції, тому можливі залишкові файли при аварійній зупинці чи збої видалення.

### Статус перевірки

Код, тестові сценарії та міграцію підготовлено; збірку, застосування міграції, Swagger і тести необхідно запустити на комп'ютері з .NET SDK та Docker. У середовищі підготовки архіву цих інструментів не було. Відсоток покриття та результат виконання тестів не підтверджено. Не заявляйте, що тести пройшли, доки не отримаєте реальний результат.

Після перевірки зафіксуйте зміни у власному Git-репозиторії: `git add .`, `git commit -m "Implement stage 3: OpenAPI, tests and resource photos"`. Історія попередніх комітів зберігається у вашому оригінальному репозиторії; цей ZIP не містить `.git`.
