-- Creates the payments table with the sample data from the task.
IF OBJECT_ID(N'dbo.ClientPayments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ClientPayments
    (
        Id       bigint       NOT NULL CONSTRAINT PK_ClientPayments PRIMARY KEY,
        ClientId bigint       NOT NULL,
        Dt       datetime2(0) NOT NULL,
        Amount   money        NOT NULL
    );

    -- Lets the function read only the requested client and date range.
    CREATE INDEX IX_ClientPayments_ClientId_Dt
        ON dbo.ClientPayments (ClientId, Dt)
        INCLUDE (Amount);

    INSERT INTO dbo.ClientPayments (Id, ClientId, Dt, Amount)
    VALUES
        (1, 1, '2022-01-03T17:24:00', 100),
        (2, 1, '2022-01-05T17:24:14', 200),
        (3, 1, '2022-01-05T18:23:34', 250),
        (4, 1, '2022-01-07T10:12:38', 50),
        (5, 2, '2022-01-05T17:24:14', 278),
        (6, 2, '2022-01-10T12:39:29', 300);
END;
GO
