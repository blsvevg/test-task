-- Prints PASS or FAIL for each check. 

-- Tests are based on data from 01_schema_and_data.sql. Below is the copy.
-- Creates the payments table with the sample data from the task.
-- IF OBJECT_ID(N'dbo.ClientPayments', N'U') IS NULL
-- BEGIN
--     CREATE TABLE dbo.ClientPayments
--     (
--         Id       bigint       NOT NULL CONSTRAINT PK_ClientPayments PRIMARY KEY,
--         ClientId bigint       NOT NULL,
--         Dt       datetime2(0) NOT NULL,
--         Amount   money        NOT NULL
--     );

--     -- Lets the function read only the requested client and date range.
--     CREATE INDEX IX_ClientPayments_ClientId_Dt
--         ON dbo.ClientPayments (ClientId, Dt)
--         INCLUDE (Amount);

--     INSERT INTO dbo.ClientPayments (Id, ClientId, Dt, Amount)
--     VALUES
--         (1, 1, '2022-01-03T17:24:00', 100),
--         (2, 1, '2022-01-05T17:24:14', 200),
--         (3, 1, '2022-01-05T18:23:34', 250),
--         (4, 1, '2022-01-07T10:12:38', 50),
--         (5, 2, '2022-01-05T17:24:14', 278),
--         (6, 2, '2022-01-10T12:39:29', 300);
-- END;
-- GO

SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @Expected TABLE (Dt date PRIMARY KEY, Amount money NOT NULL);
DECLARE @Actual   TABLE (Dt date, Amount money);

-- 1. Example 1 from the task
INSERT INTO @Expected VALUES
    ('2022-01-02', 0), ('2022-01-03', 100), ('2022-01-04', 0),
    ('2022-01-05', 450), ('2022-01-06', 0), ('2022-01-07', 50);
INSERT INTO @Actual
SELECT Dt, Amount FROM dbo.GetClientDailyPayments(1, '2022-01-02', '2022-01-07');

-- EXCEPT ignores duplicates, so the row count is compared too.
IF (SELECT COUNT(*) FROM @Actual) = 6
  AND NOT EXISTS (SELECT Dt, Amount FROM @Expected EXCEPT SELECT Dt, Amount FROM @Actual)
  AND NOT EXISTS (SELECT Dt, Amount FROM @Actual EXCEPT SELECT Dt, Amount FROM @Expected)
    PRINT 'PASS: example 1';
ELSE
    PRINT 'FAIL: example 1';

-- 2. Example 2 from the task
DELETE FROM @Expected;
DELETE FROM @Actual;
INSERT INTO @Expected VALUES
    ('2022-01-04', 0), ('2022-01-05', 278), ('2022-01-06', 0), ('2022-01-07', 0),
    ('2022-01-08', 0), ('2022-01-09', 0), ('2022-01-10', 300), ('2022-01-11', 0);
INSERT INTO @Actual
SELECT Dt, Amount FROM dbo.GetClientDailyPayments(2, '2022-01-04', '2022-01-11');

IF (SELECT COUNT(*) FROM @Actual) = 8
  AND NOT EXISTS (SELECT Dt, Amount FROM @Expected EXCEPT SELECT Dt, Amount FROM @Actual)
  AND NOT EXISTS (SELECT Dt, Amount FROM @Actual EXCEPT SELECT Dt, Amount FROM @Expected)
    PRINT 'PASS: example 2';
ELSE
    PRINT 'FAIL: example 2';

-- 3. 26 years: the right number of distinct days between the right ends means no gaps or duplicates
IF EXISTS
(
    SELECT 1
    FROM dbo.GetClientDailyPayments(1, '2000-01-01', '2025-12-31')
    HAVING COUNT(*) = 9497
        AND COUNT(DISTINCT Dt) = 9497
        AND MIN(Dt) = '2000-01-01'
        AND MAX(Dt) = '2025-12-31'
        AND SUM(Amount) = 600
)
    PRINT 'PASS: multi-year range';
ELSE
    PRINT 'FAIL: multi-year range';

-- 4. Client without payments
IF EXISTS
(
    SELECT 1
    FROM dbo.GetClientDailyPayments(-1, '2022-01-01', '2022-01-31')
    HAVING COUNT(*) = 31 AND MIN(Amount) = 0 AND MAX(Amount) = 0
)
    PRINT 'PASS: client without payments';
ELSE
    PRINT 'FAIL: client without payments';

-- 5. Single-day range
IF EXISTS
(
    SELECT 1
    FROM dbo.GetClientDailyPayments(1, '2022-01-05', '2022-01-05')
    HAVING COUNT(*) = 1 AND SUM(Amount) = 450
)
    PRINT 'PASS: single-day range';
ELSE
    PRINT 'FAIL: single-day range';

-- 6. Day boundaries: 00:00:00 and 23:59:59 count, midnight of the next day does not
-- Test rows are added inside a transaction that is rolled back at the end.
BEGIN TRANSACTION;

INSERT INTO dbo.ClientPayments (Id, ClientId, Dt, Amount)
VALUES (-1, -1, '2022-02-01T00:00:00', 1),
       (-2, -1, '2022-02-02T23:59:59', 10),
       (-3, -1, '2022-02-03T00:00:00', 100);

IF EXISTS
(
    SELECT 1
    FROM dbo.GetClientDailyPayments(-1, '2022-02-01', '2022-02-02')
    HAVING COUNT(*) = 2 AND MIN(Amount) = 1 AND MAX(Amount) = 10
)
    PRINT 'PASS: day boundaries';
ELSE
    PRINT 'FAIL: day boundaries';

ROLLBACK TRANSACTION;

-- 7. Reversed date ranges
IF NOT EXISTS (SELECT 1 FROM dbo.GetClientDailyPayments(1, '2022-01-07', '2022-01-02'))
    PRINT 'PASS: reversed date range';
ELSE
    PRINT 'FAIL: reversed date range';

-- 8. NULL date ranges
IF NOT EXISTS (SELECT 1 FROM dbo.GetClientDailyPayments(1, NULL, '2022-01-07'))
  AND NOT EXISTS (SELECT 1 FROM dbo.GetClientDailyPayments(1, '2022-01-02', NULL))
    PRINT 'PASS: NULL date range';
ELSE
    PRINT 'FAIL: NULL date range';
GO
