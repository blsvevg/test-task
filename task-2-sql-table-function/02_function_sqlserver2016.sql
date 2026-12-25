-- Returns one row per day from @Sd to @Ed (both included) with the client's
-- payment total for that day, or 0 if there were no payments.
-- A reversed or NULL range returns no rows.
--
-- Usage: SELECT Dt, Amount
--        FROM dbo.GetClientDailyPayments(1, '2022-01-02', '2022-01-07')
--        ORDER BY Dt;
--
-- SQL Server 2016 version
CREATE OR ALTER FUNCTION dbo.GetClientDailyPayments
(
    @ClientId bigint,
    @Sd date,
    @Ed date
)
RETURNS TABLE
AS
RETURN
WITH SixteenRows AS
(
    -- Row generator: 16 dummy rows. The values are never used, only the row count matters.
    SELECT x
    FROM (VALUES (0),(0),(0),(0),(0),(0),(0),(0),
            (0),(0),(0),(0),(0),(0),(0),(0)) AS v(x)
),
Numbers AS
(
    -- Numbers 0, 1, 2, ... one per day in the range.
    -- The cross join allows up to 16^6 = 16.7M rows (covers the whole date type);
    -- TOP stops at the number of days requested.
    SELECT TOP (CASE WHEN @Sd <= @Ed THEN DATEDIFF(DAY, @Sd, @Ed) + 1 ELSE 0 END)
        ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) - 1 AS n
    FROM SixteenRows a CROSS JOIN SixteenRows b CROSS JOIN SixteenRows c
        CROSS JOIN SixteenRows d CROSS JOIN SixteenRows e CROSS JOIN SixteenRows f
    ORDER BY n -- guarantees TOP keeps the lowest numbers
),
Payments AS
(
    -- Totals for the days that have payments.
    SELECT CAST(Dt AS date) AS Dt, SUM(Amount) AS Amount
    FROM dbo.ClientPayments
    WHERE ClientId = @ClientId
        AND CAST(Dt AS date) BETWEEN @Sd AND @Ed
    GROUP BY CAST(Dt AS date)
)
SELECT d.Dt, ISNULL(p.Amount, 0) AS Amount
FROM (SELECT DATEADD(DAY, n, @Sd) AS Dt FROM Numbers) AS d
LEFT JOIN Payments AS p ON p.Dt = d.Dt;
GO
