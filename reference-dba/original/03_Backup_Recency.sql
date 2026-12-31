/*
================================================================================================
SQL Server DBA Daily Checklist
Script: 03_Backup_Recency.sql
Check: Backup Recency

Purpose:
  Compares the latest backup recorded in msdb with simple age thresholds so missing or stale backups stand out quickly.

How to run:
  Open in SSMS and execute as-is. Any configurable values are declared below with defaults.

Parameters:
  @FullBackupHours int = 26 -- Maximum acceptable age of latest full backup (in hours)
  @CheckDifferential bit = 1 -- Controls whether to check differential backups or not
  @DiffBackupHours int = 26 -- Maximum acceptable age of latest differential backup (in hours)
  @LogBackupMinutes int = 90 -- Maximum acceptable age of latest transaction log backup (in minutes)
  @IncludeSystemDatabases bit = 1 -- Set 0 if you want to exclude system databases

What it shows:
  -1- Latest full, differential, and log backup finish times.
    - Backup ages in hours/minutes.
    - A simple CRITICAL/INFO/OK status based on the configured thresholds.

DBA notes:
  - tempdb and database snapshots are excluded.
  - Differential checking is on by default, but be aware that a differential backup may not part of every valid strategy - so you can change the @CheckDifferential parameter to zero .
  - On AGs, local msdb may not contain a backup taken on another replica.

References / further reading:
  - SQL Server Database Backup and Missing Backup History Scripts: https://www.mssqltips.com/sqlservertip/1601/script-to-retrieve-sql-server-database-backup-history-and-no-backups/

Safety:
  Read-only. No configuration, schema, or data changes are made.
================================================================================================
*/
SET NOCOUNT ON;

DECLARE @FullBackupHours int = 26; -- Maximum acceptable age of latest full backup (in hours)
DECLARE @CheckDifferential bit = 1; -- Controls whether to check differential backups or not
DECLARE @DiffBackupHours int = 26; -- Maximum acceptable age of latest differential backup (in hours)
DECLARE @LogBackupMinutes int = 90; -- Maximum acceptable age of latest transaction log backup (in minutes)
DECLARE @IncludeSystemDatabases bit = 1; -- Set 0 if you want to exclude system databases

;WITH backup_history AS
( SELECT database_name,
         MAX(CASE WHEN type = 'D' THEN backup_finish_date END) AS last_full,
         MAX(CASE WHEN type = 'I' THEN backup_finish_date END) AS last_diff,
         MAX(CASE WHEN type = 'L' THEN backup_finish_date END) AS last_log
  FROM msdb.dbo.backupset
  GROUP BY database_name
), backup_check AS
( SELECT db.name AS database_name,
         db.database_id,
         db.recovery_model_desc,
         hist.last_full,
         hist.last_diff,
         hist.last_log,
         DATEDIFF(HOUR, hist.last_full, GETDATE()) AS full_age_hours,
         DATEDIFF(HOUR, hist.last_diff, GETDATE()) AS diff_age_hours,
         DATEDIFF(MINUTE, hist.last_log, GETDATE()) AS log_age_minutes
    FROM sys.databases AS db LEFT JOIN backup_history AS hist ON hist.database_name = db.name
    WHERE db.name <> N'tempdb' AND db.source_database_id IS NULL AND db.state_desc = N'ONLINE' AND (@IncludeSystemDatabases = 1 OR db.database_id > 4)
)
SELECT CASE WHEN last_full IS NULL OR full_age_hours > @FullBackupHours THEN 'CRITICAL'
            WHEN database_id > 4 AND recovery_model_desc IN ('FULL','BULK_LOGGED') AND (last_log IS NULL OR log_age_minutes > @LogBackupMinutes) THEN 'CRITICAL'
            WHEN @CheckDifferential = 1 AND database_id > 4 AND (last_diff IS NULL OR diff_age_hours > @DiffBackupHours) THEN 'INFO'
            ELSE 'OK' END AS status,
    database_name, recovery_model_desc, last_full, full_age_hours, last_diff, diff_age_hours, last_log, log_age_minutes
FROM backup_check
ORDER BY status, database_name;
