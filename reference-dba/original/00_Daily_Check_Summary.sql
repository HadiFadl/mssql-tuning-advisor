/*
================================================================================================
SQL Server DBA Daily Checklist
Script: 00_Daily_Check_Summary.sql
Check: Daily Check Summary

Purpose:
  A first-pass morning check. It returns a handful of separate result sets for the items that usually deserve a quick look before digging into the detailed scripts.

How to run:
  Open in SSMS and execute as-is. Any configurable values are declared below with defaults.

Parameters:
  @HoursBack int = 24 -- look-back for SQL Agent failures
  @FullBackupHours int = 26 -- full-backup age threshold
  @LogBackupMinutes int = 90 -- log-backup age threshold for FULL/BULK_LOGGED databases
  @DiskFreePct decimal(5,2) = 15.0 -- volume free-space threshold
  @LongRequestMinutes int = 15 -- long-running request threshold

What it shows:
  -1- Instance start time and version information.
  -2- Databases not ONLINE or not MULTI_USER.
  -3- Missing/stale full and log backups.
  -4- Failed SQL Agent job outcomes.
  -5- Volumes below the free-space threshold.
  -6- Current blocking requests
  -7- Long-running requests.

DBA notes:
  - Use the matching detailed script when a section returns a problem.
  - Backup history is read from local msdb; Availabity Group backup preference can mean the latest backup is recorded on another replica.
  - This summary intentionally stays small instead of duplicating every detailed script.

References / further reading:
  - Comprehensive SQL Server Monitoring Report via Email: https://www.mssqltips.com/sqlservertip/5167/comprehensive-sql-server-monitoring-report-via-email/
  - SQL Server Monitoring Checklist: https://www.mssqltips.com/sqlservertip/2522/sql-server-monitoring-checklist/

Safety:
  Read-only. No configuration, schema, or data changes are made.
================================================================================================
*/
SET NOCOUNT ON;

DECLARE @HoursBack int = 24; -- look-back for SQL Agent failures
DECLARE @FullBackupHours int = 26; -- full-backup age threshold
DECLARE @LogBackupMinutes int = 90; -- log-backup age threshold for FULL/BULK_LOGGED databases
DECLARE @DiskFreePct decimal(5,2) = 15.0; -- volume free-space threshold
DECLARE @LongRequestMinutes int = 15; -- long-running request threshold

PRINT '1 - Instance';
SELECT @@SERVERNAME AS server_name,
    sysinfo.sqlserver_start_time, 
    DATEDIFF(DAY, sysinfo.sqlserver_start_time, GETDATE()) AS uptime_days,
    CONVERT(varchar(30), SERVERPROPERTY('ProductVersion')) AS product_version,
    CONVERT(nvarchar(128), SERVERPROPERTY('Edition')) AS edition
FROM sys.dm_os_sys_info AS sysinfo;

PRINT '2 - Databases needing attention';
SELECT name AS database_name, 
	state_desc, 
	user_access_desc, 
	recovery_model_desc, 
	log_reuse_wait_desc
FROM sys.databases
WHERE state_desc <> N'ONLINE' OR user_access_desc <> N'MULTI_USER'
ORDER BY name;

PRINT '3 - Backup gaps';
SELECT   db.name AS database_name,  db.recovery_model_desc, bkp.last_full, bkp.last_log,
    CASE WHEN bkp.last_full IS NULL THEN 'NO FULL BACKUP'
         WHEN bkp.last_full < DATEADD(HOUR, -@FullBackupHours, GETDATE()) THEN 'FULL BACKUP OLD'
         WHEN db.database_id > 4 AND db.recovery_model_desc IN ('FULL','BULK_LOGGED') AND bkp.last_log IS NULL THEN 'NO LOG BACKUP'
         WHEN db.database_id > 4 AND db.recovery_model_desc IN ('FULL','BULK_LOGGED') AND bkp.last_log < DATEADD(MINUTE, -@LogBackupMinutes, GETDATE()) THEN 'LOG BACKUP OLD'
    END AS needs_attention
FROM sys.databases AS db LEFT JOIN (SELECT	database_name, MAX(CASE WHEN type = 'D' THEN backup_finish_date END) AS last_full, MAX(CASE WHEN type = 'L' THEN backup_finish_date END) AS last_log
									FROM	msdb.dbo.backupset GROUP BY database_name) bkp ON bkp.database_name = db.name
WHERE db.name <> N'tempdb' AND db.source_database_id IS NULL AND db.state_desc = N'ONLINE' AND (bkp.last_full IS NULL OR bkp.last_full < DATEADD(HOUR, -@FullBackupHours, GETDATE())  OR (db.database_id > 4 AND db.recovery_model_desc IN ('FULL','BULK_LOGGED') AND (bkp.last_log IS NULL OR bkp.last_log < DATEADD(MINUTE, -@LogBackupMinutes, GETDATE()))))
ORDER BY db.name;

PRINT '4 - Failed SQL Agent jobs';

SELECT job.name AS job_name, msdb.dbo.agent_datetime(hist.run_date, hist.run_time) AS run_datetime, hist.run_duration, hist.message
FROM msdb.dbo.sysjobhistory AS hist INNER JOIN msdb.dbo.sysjobs AS job  ON job.job_id = hist.job_id
WHERE hist.step_id = 0 AND hist.run_status = 0 AND msdb.dbo.agent_datetime(hist.run_date, hist.run_time) >= DATEADD(HOUR, -@HoursBack, GETDATE())
ORDER BY run_datetime DESC;

PRINT '5 - Volumes low on free space';
SELECT volume_mount_point, logical_volume_name, CONVERT(decimal(12,2), total_bytes / 1073741824.0) AS total_gb, CONVERT(decimal(12,2), available_bytes / 1073741824.0) AS free_gb,
    CONVERT(decimal(5,2), available_bytes * 100.0 / NULLIF(total_bytes, 0)) AS free_pct
FROM (SELECT DISTINCT vs.volume_mount_point, vs.logical_volume_name, vs.total_bytes, vs.available_bytes
      FROM sys.master_files AS mf CROSS APPLY sys.dm_os_volume_stats(mf.database_id, mf.file_id) AS vs) volume_info
WHERE available_bytes * 100.0 / NULLIF(total_bytes, 0) < @DiskFreePct
ORDER BY free_pct;

PRINT '6 - Current blocking';
SELECT wt.session_id AS blocked_session_id, wt.blocking_session_id, DB_NAME(req.database_id) AS database_name, wt.wait_type, wt.wait_duration_ms / 1000 AS wait_seconds, wt.resource_description
FROM sys.dm_os_waiting_tasks AS wt LEFT JOIN sys.dm_exec_requests AS req ON req.session_id = wt.session_id
WHERE wt.blocking_session_id IS NOT NULL AND wt.blocking_session_id <> 0
ORDER BY wt.wait_duration_ms DESC;

PRINT '7 - Long-running requests';
SELECT req.session_id, DB_NAME(req.database_id) AS database_name, req.status, req.command, req.total_elapsed_time / 60000 AS elapsed_minutes,
    req.cpu_time / 1000 AS cpu_seconds, req.wait_type
FROM sys.dm_exec_requests AS req INNER JOIN sys.dm_exec_sessions AS exs ON exs.session_id = req.session_id
WHERE exs.is_user_process = 1  AND req.session_id <> @@SPID  AND req.total_elapsed_time >= @LongRequestMinutes * 60000
ORDER BY req.total_elapsed_time DESC;
