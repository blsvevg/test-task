-- Returns one row per day from @Sd to @Ed (both included) with the client's
-- payment total for that day, or 0 if there were no payments.
-- A reversed or NULL range returns no rows.
--
-- Usage: SELECT Dt, Amount
--        FROM dbo.GetClientDailyPayments(1, '2022-01-02', '2022-01-07')
--        ORDER BY Dt;
--
-- SQL Server 2022+ (compatibility level 160) version: GENERATE_SERIES replaces SixteenRows and Numbers from 02_function_sqlserver2016.sql
CREATE OR ALTER FUNCTION dbo.GetClientDailyPayments
(
    @ClientId bigint,
    @Sd date,
    @Ed date
)
RETURNS TABLE
AS
RETURN
WITH Payments AS
(
    SELECT CAST(Dt AS date) AS Dt, SUM(Amount) AS Amount
    FROM dbo.ClientPayments
    WHERE ClientId = @ClientId
        AND CAST(Dt AS date) BETWEEN @Sd AND @Ed
    GROUP BY CAST(Dt AS date)
)
SELECT d.Dt, ISNULL(p.Amount, 0) AS Amount
FROM (
    SELECT DATEADD(DAY, value, @Sd) AS Dt
    FROM GENERATE_SERIES(0, DATEDIFF(DAY, @Sd, @Ed))
    WHERE @Sd <= @Ed -- otherwise a reversed range would count downwards
) AS d
LEFT JOIN Payments AS p ON p.Dt = d.Dt;
