-- MySQL 8.0.18+ / MySQL Workbench. ONLY the separate benchmark database.
-- Run the same entire script once before AddBookingSearchIndex and once after it.
USE resourcebooking_perf;
ANALYZE TABLE Bookings, Resources, Users;
SHOW INDEX FROM Bookings;
SELECT @resource_id := Id FROM Resources WHERE Name = 'Benchmark room';
SELECT COUNT(*) AS total_bookings,
       SUM(Status = 'Confirmed') AS confirmed_bookings FROM Bookings;

-- Exact list projection and filters; no Include of full related entities.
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

-- Execute the actual query and show real rows, loops and elapsed time for each operator.
EXPLAIN ANALYZE
SELECT b.Id, b.ResourceId, r.Name AS ResourceName, b.UserId, u.Username,
       b.StartTime, b.EndTime, b.Status, b.CreatedAt
FROM Bookings b
JOIN Resources r ON b.ResourceId = r.Id
JOIN Users u ON b.UserId = u.Id
WHERE b.ResourceId = @resource_id AND b.Status = 'Confirmed'
  AND b.StartTime >= '2027-01-01 00:00:00' AND b.StartTime <= '2027-06-01 00:00:00'
ORDER BY b.StartTime, b.Id LIMIT 20 OFFSET 0;

-- Repeat EXPLAIN ANALYZE three to five times in both cases, report a median.
-- A separate COUNT is executed by the actual paginated API; its cost is also relevant.
EXPLAIN ANALYZE
SELECT COUNT(*) FROM Bookings b
WHERE b.ResourceId = @resource_id AND b.Status = 'Confirmed'
  AND b.StartTime >= '2027-01-01 00:00:00' AND b.StartTime <= '2027-06-01 00:00:00';
