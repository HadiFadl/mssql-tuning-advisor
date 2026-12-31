/*
================================================================================================
SQL Server DBA Daily Checklist
Script: 07_Transaction_Log_Usage.sql
Check: Transaction Log Usage

Purpose:
  Shows transaction log size and percentage used for every online database, then adds the database log-reuse reason so a full log is easier to diagnose.

How to run:
  Open in SSMS and execute as-is. Any configurable values are declared below with defaults.

Parameters:
  @WarningUsedPct decimal(5,2) = 70.0 -- Transaction los at or above 70% used are marked "WARNING"
  @CriticalUsedPct decimal(5,2) = 85.0 -- Transaction los at or above 85% used are marked "WARNING"
  @ShowAll bit = 1 -- Controls whether databases wuth normal log utilization are displayed

What it shows:
  -1- Log size, used/free MB, percent used, recovery model, and log_reuse_wait_desc.
    - CRITICAL/WARNING/OK status based on configured percent-used thresholds.

DBA notes:
  - A large log is not a problem by itself; unexpected growth or a high percentage used is the useful signal.
  - log_reuse_wait_desc often points directly to the next diagnostic step, such as LOG_BACKUP or ACTIVE_TRANSACTION.

References / further reading:
  - How to Determine SQL Server Database Transaction Log Usage: https://www.mssqltips.com/sqlservertip/1225/how-to-determine-sql-server-database-transaction-log-usage/
  - Long Running Transactions Cause SQL Server Transaction Log to Grow: https://www.mssqltips.com/sqlservertip/4666/long-running-transactions-cause-sql-server-transaction-log-to-grow/

Safety:
  Read-only. No configuration, schema, or data changes are made.
================================================================================================
*/
SET NOCOUNT ON;

DECLARE @WarningUsedPct decimal(5,2) = 70.0; -- Transaction los at or above 70% used are marked "WARNING"
DECLARE @CriticalUsedPct decimal(5,2) = 85.0; -- Transaction los at or above 85% used are marked "WARNING"
DECLARE @ShowAll bit = 1; -- Controls whether databases wuth normal log utilization are displayed

DROP TABLE IF EXISTS #logspace;

CREATE TABLE #logspace (
	database_name nvarchar(255),
    log_size_mb float,
    log_space_used_pct float,
    status int
);

INSERT INTO #logspace
EXEC ('DBCC SQLPERF(LOGSPACE) WITH NO_INFOMSGS');

SELECT  CASE WHEN lspace.log_space_used_pct >= @CriticalUsedPct THEN 'CRITICAL'
			 WHEN lspace.log_space_used_pct >= @WarningUsedPct  THEN 'WARNING'  ELSE 'OK' END AS status,
    lspace.database_name, db.recovery_model_desc, db.log_reuse_wait_desc,
    CONVERT(decimal(18,2), lspace.log_size_mb) AS log_size_mb,
    CONVERT(decimal(6,2), lspace.log_space_used_pct) AS log_used_pct,
    CONVERT(decimal(18,2), lspace.log_size_mb * lspace.log_space_used_pct / 100.0) AS log_used_mb,
    CONVERT(decimal(18,2), lspace.log_size_mb * (100.0 - lspace.log_space_used_pct) / 100.0) AS log_free_mb
FROM #logspace AS lspace INNER JOIN sys.databases AS db ON db.name = lspace.database_name
WHERE db.state_desc = N'ONLINE'  AND (lspace.log_space_used_pct >= @WarningUsedPct OR lspace.log_space_used_pct >= @CriticalUsedPct OR @ShowAll = 1)
ORDER BY lspace.log_space_used_pct DESC, lspace.database_name;

DROP TABLE IF EXISTS #logspace;
