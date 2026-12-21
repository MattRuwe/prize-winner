-- A production copy's people, made unreachable, and its logins replaced (ephemeral environments).
--
-- Run by tools/env/prod-copy.sh in a throwaway LOCAL SQL Server container, after
-- tools/sql/scrub-credentials.sql and before anything leaves this machine: the unscrubbed data
-- never reaches the cloud environment. Ends by counting what's left and fails if anything is.
--
-- The caller prepends one line declaring @AdminPasswordHash, the environment password as an
-- ASP.NET Core Identity hash (tools/env/identity-hash.py):
--   DECLARE @AdminPasswordHash nvarchar(max) = N'AQAAAAIAAYag...';
-- Not a sqlcmd -v variable: sqlcmd drops a value's trailing '=', which is base64 padding, and the
-- hash silently stops matching any password. Without the declaration this batch doesn't compile,
-- so nothing runs.
--
-- What it does:
--   - every non-administrator's email and user name becomes user<n>@example.invalid (the
--     .invalid TLD can never deliver), and their phone number is cleared
--   - administrators keep their email (they are the people testing) and get the environment's
--     password; everyone else's password is cleared, so no production password works
--   - external logins are deleted (tokens were deleted by scrub-credentials.sql), and every
--     security stamp changes, so no production cookie or session works either
--
-- HOW TO ADD ONE: the project's own contact columns (a Customers.Email, a Contacts.Phone) go in
-- #contacts below, with the fake each gets. Names, addresses and history stay real: they're what
-- makes a production copy worth testing against.

SET NOCOUNT ON;

-- Administrators: users in the Administrator role.
SELECT u.Id INTO #admins
FROM dbo.AspNetUsers u
WHERE EXISTS (SELECT 1 FROM dbo.AspNetUserRoles ur JOIN dbo.AspNetRoles r ON r.Id = ur.RoleId
              WHERE ur.UserId = u.Id AND r.Name = N'Administrator');

;WITH numbered AS (
    SELECT u.*, ROW_NUMBER() OVER (ORDER BY u.Id) AS n
    FROM dbo.AspNetUsers u
    WHERE u.Id NOT IN (SELECT Id FROM #admins)
)
UPDATE numbered SET
    Email = CONCAT(N'user', n, N'@example.invalid'),
    NormalizedEmail = UPPER(CONCAT(N'user', n, N'@example.invalid')),
    UserName = CONCAT(N'user', n, N'@example.invalid'),
    NormalizedUserName = UPPER(CONCAT(N'user', n, N'@example.invalid')),
    PhoneNumber = NULL,
    PasswordHash = NULL;

UPDATE dbo.AspNetUsers SET PasswordHash = @AdminPasswordHash, LockoutEnd = NULL, AccessFailedCount = 0
WHERE Id IN (SELECT Id FROM #admins);

UPDATE dbo.AspNetUsers SET SecurityStamp = CONVERT(nvarchar(36), NEWID()), ConcurrencyStamp = CONVERT(nvarchar(36), NEWID());
DELETE FROM dbo.AspNetUserLogins;

-- The project's own contact columns. Kind: email (a unique .invalid address per row) or clear (NULL).
CREATE TABLE #contacts (TableName sysname NOT NULL, ColumnName sysname NOT NULL, Kind nvarchar(10) NOT NULL);
-- INSERT INTO #contacts VALUES (N'Customers', N'Email', N'email');
-- INSERT INTO #contacts VALUES (N'Customers', N'Phone', N'clear');

DECLARE @table sysname, @column sysname, @kind nvarchar(10), @sql nvarchar(max);
DECLARE contacts CURSOR LOCAL FAST_FORWARD FOR SELECT TableName, ColumnName, Kind FROM #contacts;
OPEN contacts;
FETCH NEXT FROM contacts INTO @table, @column, @kind;
WHILE @@FETCH_STATUS = 0
BEGIN
    IF COL_LENGTH(N'dbo.' + @table, @column) IS NOT NULL
    BEGIN
        SET @sql = CASE @kind
            WHEN N'email' THEN N';WITH x AS (SELECT ' + QUOTENAME(@column) + N' AS c, ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n FROM dbo.'
                + QUOTENAME(@table) + N' WHERE ' + QUOTENAME(@column) + N' IS NOT NULL) UPDATE x SET c = CONCAT(N''' + @table + N''', n, N''@example.invalid'')'
            ELSE N'UPDATE dbo.' + QUOTENAME(@table) + N' SET ' + QUOTENAME(@column) + N' = NULL' END;
        EXEC sp_executesql @sql;
    END
    FETCH NEXT FROM contacts INTO @table, @column, @kind;
END
CLOSE contacts;
DEALLOCATE contacts;

-- What's left: a reachable address on a non-administrator, or a password other than the environment's.
DECLARE @left int;
SELECT @left = COUNT(*) FROM dbo.AspNetUsers
WHERE (Id NOT IN (SELECT Id FROM #admins) AND (Email NOT LIKE N'%@example.invalid' OR PhoneNumber IS NOT NULL OR PasswordHash IS NOT NULL))
   OR (Id IN (SELECT Id FROM #admins) AND PasswordHash <> @AdminPasswordHash);
SET @left += (SELECT COUNT(*) FROM dbo.AspNetUserLogins);
DECLARE @adminCount int = (SELECT COUNT(*) FROM #admins);
IF @left > 0
    RAISERROR(N'%d row(s) still reachable or holding a production password. Nothing leaves this machine.', 16, 1, @left);
ELSE
    PRINT CONCAT(N'Contacts scrubbed; ', @adminCount, N' administrator(s) take the environment password.');
