-- Виконувати лише в основній базі розробки після застосування міграцій.
USE resourcebooking_dev;
INSERT INTO Users (Username, Email, Role)
VALUES ('Demo owner', 'stage3-owner@example.test', 'manager'),
       ('Demo client', 'stage3-client@example.test', 'client')
ON DUPLICATE KEY UPDATE Email = VALUES(Email);
SELECT Id, Username, Email, Role FROM Users
WHERE Email IN ('stage3-owner@example.test', 'stage3-client@example.test');
