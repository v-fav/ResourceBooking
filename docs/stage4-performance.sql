-- MySQL 8.0.18+ / MySQL Workbench. Лише окрема тестова база.
-- Виконати однакові запити з вимкненим та увімкненим складеним індексом.
USE resourcebooking_perf;
ANALYZE TABLE Bookings, Resources, Users;
SHOW INDEX FROM Bookings;
SELECT @resource_id := Id FROM Resources WHERE Name = 'Benchmark room';
SELECT COUNT(*) AS total_bookings,
       SUM(Status = 'Confirmed') AS confirmed_bookings FROM Bookings;

-- Проєкція та фільтри списку без завантаження повних пов’язаних сутностей.
-- WHERE ResourceId = ... AND Status = 'Confirmed' AND StartTime >= ... AND StartTime <= ...
-- ORDER BY StartTime ASC, Id ASC; LIMIT 20 OFFSET 0
EXPLAIN
SELECT b.Id, b.ResourceId, r.Name AS ResourceName, b.UserId, u.Username,
       b.StartTime, b.EndTime, b.Status, b.CreatedAt
FROM Bookings b
JOIN Resources r ON b.ResourceId = r.Id
JOIN Users u ON b.UserId = u.Id
WHERE b.ResourceId = @resource_id AND b.Status = 'Confirmed'
  AND b.StartTime >= '2027-01-01 00:00:00' AND b.StartTime <= '2027-06-01 00:00:00'
ORDER BY b.StartTime, b.Id LIMIT 20 OFFSET 0;

-- Виконання запиту з відображенням кількості рядків, циклів і часу кожного оператора.
EXPLAIN ANALYZE
SELECT b.Id, b.ResourceId, r.Name AS ResourceName, b.UserId, u.Username,
       b.StartTime, b.EndTime, b.Status, b.CreatedAt
FROM Bookings b
JOIN Resources r ON b.ResourceId = r.Id
JOIN Users u ON b.UserId = u.Id
WHERE b.ResourceId = @resource_id AND b.Status = 'Confirmed'
  AND b.StartTime >= '2027-01-01 00:00:00' AND b.StartTime <= '2027-06-01 00:00:00'
ORDER BY b.StartTime, b.Id LIMIT 20 OFFSET 0;

-- Повторити EXPLAIN ANALYZE 3–5 разів для обох варіантів і визначити медіану.
-- Окремий запит COUNT для підрахунку загальної кількості записів під час пагінації.
EXPLAIN ANALYZE
SELECT COUNT(*) FROM Bookings b
WHERE b.ResourceId = @resource_id AND b.Status = 'Confirmed'
  AND b.StartTime >= '2027-01-01 00:00:00' AND b.StartTime <= '2027-06-01 00:00:00';
