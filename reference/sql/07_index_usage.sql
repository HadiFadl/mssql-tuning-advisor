-- SQL Server 2022 | server_optional | Lab draft. No configuration changes.
-- Bind as typed parameters: @object_id int
-- A missing row is not a zero. Count operations, not modified rows.
SELECT u.database_id, u.object_id, u.index_id, u.user_seeks, u.user_scans,
       u.user_lookups, u.user_updates, s.sqlserver_start_time,
       SYSUTCDATETIME() AS sample_utc
FROM sys.dm_db_index_usage_stats AS u
CROSS JOIN sys.dm_os_sys_info AS s
WHERE u.database_id = DB_ID() AND u.object_id = @object_id;
