-- Every stored credential in a copy of production, blanked.
--
-- Run through `sqlcmd -b -I` by tools/backup-prod.sh on a local restore (and, with the ephemeral
-- option, by tools/env.sh on a production-copy environment). A copy of production must never hold
-- a working credential: a local stack uses development stubs, and one click on a "Disconnect" or
-- "Test" button against a real token acts on a real account.
--
-- HOW TO ADD ONE: add a row to #scrub below and a matching "covers:" comment line. A guard test can
-- read the "covers:" lines and fail when an entity property marked as a secret isn't listed (TurfHand
-- had ProdCopyScrubCoverageTests for this). Every row checks its table and column exist first,
-- through dynamic SQL, so an older export that predates a column still runs. The script ends by
-- counting what's left and fails if anything is, so a caller can't go on with a credential in the
-- database.
--
-- Blank is NULL for a nullable column. A required column gets an empty string, which the code that
-- reads it must treat as "no credential".

SET NOCOUNT ON;

CREATE TABLE #scrub (
    TableName  sysname       NOT NULL,
    ColumnName sysname       NOT NULL,
    Blank      nvarchar(10)  NULL      -- NULL: set the column to NULL; otherwise this literal value
);

-- ASP.NET Core Identity's stored tokens: authenticator keys and recovery codes. Removing them only
-- turns two-factor sign-in off in the copy; passwords stay as they are.
-- covers: AspNetUserTokens.Value
INSERT INTO #scrub VALUES (N'AspNetUserTokens', N'Value', NULL);

-- Add the project's own credential columns here, e.g. a stored provider API token:
-- covers: PaymentAccounts.ApiToken
-- INSERT INTO #scrub VALUES (N'PaymentAccounts', N'ApiToken', NULL);

DECLARE @table sysname, @column sysname, @blank nvarchar(10), @sql nvarchar(max);
DECLARE @left int = 0, @count int;

DECLARE scrub CURSOR LOCAL FAST_FORWARD FOR SELECT TableName, ColumnName, Blank FROM #scrub;
OPEN scrub;
FETCH NEXT FROM scrub INTO @table, @column, @blank;
WHILE @@FETCH_STATUS = 0
BEGIN
    IF COL_LENGTH(N'dbo.' + @table, @column) IS NOT NULL
    BEGIN
        SET @sql = N'UPDATE dbo.' + QUOTENAME(@table) + N' SET ' + QUOTENAME(@column) + N' = '
                 + CASE WHEN @blank IS NULL THEN N'NULL' ELSE N'N' + QUOTENAME(@blank, '''') END;
        EXEC sp_executesql @sql;

        SET @sql = N'SELECT @count = COUNT(*) FROM dbo.' + QUOTENAME(@table) + N' WHERE '
                 + CASE WHEN @blank IS NULL
                        THEN QUOTENAME(@column) + N' IS NOT NULL'
                        ELSE QUOTENAME(@column) + N' <> N' + QUOTENAME(@blank, '''') END;
        EXEC sp_executesql @sql, N'@count int OUTPUT', @count = @count OUTPUT;
        SET @left += @count;
    END
    FETCH NEXT FROM scrub INTO @table, @column, @blank;
END
CLOSE scrub;
DEALLOCATE scrub;

IF @left > 0
    RAISERROR(N'%d row(s) still hold a credential. Drop this database before using it.', 16, 1, @left);
ELSE
    PRINT N'Credentials blanked; 0 rows left holding one.';
