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