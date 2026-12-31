/*
================================================================================================
SQL Server DBA Daily Checklist
Script: 14_TempDB_Usage.sql
Check: TempDB Usage

Purpose:
  Shows how tempdb space is split between user objects, internal objects, version store, and free space, then lists sessions with the largest net allocation counters and active requests/tasks currently allocating tempdb space.

How to run:
  Open in SSMS and execute as-is. Any configurable values are declared below with defaults.

Parameters:
  @TopSessions int = 20 -- Maximum number of the largest TempDB consuming sessions or requests. 20 means only top 20 consumers will be returned.
  @MinimumSessionMB decimal(18,2) = 10.0 -- Minimum TempDB allocation a session or request must have before being included. The default value remove sessions consuming less than 10 MB since I consider it as meaningless session.

What it shows:
  -1- Overall tempdb allocation by category.
  -2- Per-file size/free space.
  -3- Top sessions by net user-object and internal-object allocations.
  -4- Active requests/tasks currently allocating tempdb space.

DBA notes:
  - The script switches context to tempdb because these DMVs are database-specific.
  - sys.dm_db_session_space_usage counters are updated when tasks end, so the session-level result provides allocation context rather than an exact view of currently running work. The task-level result is the better view of requests currently allocating tempdb space.

References / further reading:
  - Track SQL Server TempDB Space Usage: https://www.mssqltips.com/sqlservertip/4356/track-sql-server-tempdb-space-usage/

Safety:
  Read-only. No configuration, schema, or data changes are made.
================================================================================================
*/
SET NOCOUNT ON;

DECLARE @TopSessions int = 20; -- Maximum number of the largest TempDB consuming sessions or requests.
DECLARE @MinimumSessionMB decimal(18,2) = 10.0; -- Minimum TempDB allocation a session or request must have before being included.

USE tempdb;


PRINT '1 - Overall tempdb allocation by category';

SELECT CONVERT(decimal(18,2), SUM(user_object_reserved_page_count) * 8.0 / 1024) AS user_objects_mb,
       CONVERT(decimal(18,2), SUM(internal_object_reserved_page_count) * 8.0 / 1024) AS internal_objects_mb,
       CONVERT(decimal(18,2), SUM(version_store_reserved_page_count) * 8.0 / 1024) AS version_store_mb,
       CONVERT(decimal(18,2), SUM(unallocated_extent_page_count) * 8.0 / 1024) AS free_space_mb,
       CONVERT(decimal(18,2), SUM(mixed_extent_page_count) * 8.0 / 1024) AS mixed_extents_mb
FROM sys.dm_db_file_space_usage;


PRINT '2 -  Per-file size/free space';

SELECT files.file_id, files.name AS logical_file_name, files.physical_name,
       CONVERT(decimal(18,2), files.size * 8.0 / 1024) AS file_size_mb,
       CONVERT(decimal(18,2), usage.unallocated_extent_page_count * 8.0 / 1024) AS free_space_mb
FROM sys.database_files AS files LEFT JOIN sys.dm_db_file_space_usage AS usage  ON usage.file_id = files.file_id
WHERE files.type = 0
ORDER BY files.file_id;


PRINT '3 - Top sessions by net user-object and internal-object allocations';

;WITH session_usage AS (
 SELECT su.session_id,
        (su.user_objects_alloc_page_count - su.user_objects_dealloc_page_count) * 8.0 / 1024 AS user_objects_mb,
        (su.internal_objects_alloc_page_count - su.internal_objects_dealloc_page_count) * 8.0 / 1024 AS internal_objects_mb
 FROM sys.dm_db_session_space_usage AS su
)
SELECT TOP (@TopSessions)
    usage.session_id, ss.login_name, ss.host_name, ss.program_name,
    CONVERT(decimal(18,2), usage.user_objects_mb) AS user_objects_mb,
    CONVERT(decimal(18,2), usage.internal_objects_mb) AS internal_objects_mb,
    CONVERT(decimal(18,2), usage.user_objects_mb + usage.internal_objects_mb) AS total_net_mb
FROM session_usage AS usage LEFT JOIN sys.dm_exec_sessions AS ss  ON ss.session_id = usage.session_id
WHERE usage.session_id <> @@SPID AND usage.user_objects_mb + usage.internal_objects_mb >= @MinimumSessionMB
ORDER BY total_net_mb DESC;


PRINT '4 - Active requests/tasks currently allocating tempdb space';

;WITH task_usage AS (
 SELECT tu.session_id, tu.request_id,
        SUM(tu.user_objects_alloc_page_count - tu.user_objects_dealloc_page_count) * 8.0 / 1024 AS user_objects_mb,
        SUM(tu.internal_objects_alloc_page_count - tu.internal_objects_dealloc_page_count) * 8.0 / 1024 AS internal_objects_mb
 FROM sys.dm_db_task_space_usage AS tu
 GROUP BY tu.session_id, tu.request_id
)
SELECT TOP (@TopSessions)
    usage.session_id, usage.request_id, ss.login_name, ss.host_name, ss.program_name, req.status, req.command,
    CONVERT(decimal(18,2), usage.user_objects_mb) AS user_objects_mb,
    CONVERT(decimal(18,2), usage.internal_objects_mb) AS internal_objects_mb,
    CONVERT(decimal(18,2), usage.user_objects_mb + usage.internal_objects_mb) AS total_net_mb
FROM task_usage AS usage LEFT JOIN sys.dm_exec_sessions AS ss  ON ss.session_id = usage.session_id
					     LEFT JOIN sys.dm_exec_requests AS req  ON req.session_id = usage.session_id AND req.request_id = usage.request_id
WHERE usage.session_id <> @@SPID AND usage.user_objects_mb + usage.internal_objects_mb >= @MinimumSessionMB
ORDER BY total_net_mb DESC;
