-- SQL Server 2022 | server_optional | Lab draft. No configuration changes.
-- Bind as typed parameters: none
-- Includes all waits. Filter idle categories using a versioned policy downstream.
SELECT w.wait_type, w.waiting_tasks_count, w.wait_time_ms, w.signal_wait_time_ms,
       s.sqlserver_start_time, SYSUTCDATETIME() AS sample_utc
FROM sys.dm_os_wait_stats AS w
CROSS JOIN sys.dm_os_sys_info AS s;
