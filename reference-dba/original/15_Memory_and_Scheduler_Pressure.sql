/*
================================================================================================
SQL Server DBA Daily Checklist
Script: 15_Memory_and_Scheduler_Pressure.sql
Check: Memory and Scheduler Pressure

Purpose:
  Provides a compact snapshot of Windows memory availability, SQL Server process memory state, and visible scheduler queues.

How to run:
  Open in SSMS and execute as-is. Any configurable values are declared below with defaults.

Parameters:
  @LowAvailableMemoryPct decimal(5,2) = 5.0 -- Percentage of server physiocal memory available below which the script flags memory for review. With 5, available memory below 5% triggers the condition.
  @RunnableTasksWarning int = 1 -- Scheduler runnable-task threshold used to identify possible CPU/scheduler pressure. With 1, the presence of at least one runnable task on a visible online scheduler can cause the scheduler result to be marked for review.

What it shows:
  -1- Total/available physical memory and a simple low-memory flag.
  -2- SQL Server process memory utilization and low-memory flags.
  -3- Average/max runnable tasks and active worker information for visible online schedulers.

DBA notes:
  - The cited memory article treats very low available physical memory as a starting point, not a complete diagnosis. Baselines matter.
  - A runnable task count repeatedly above zero is more meaningful than a single brief sample.
  - This is a point-in-time check; use sustained monitoring for capacity decisions.

References / further reading:
  - How to Identify Microsoft SQL Server Memory Bottlenecks: https://www.mssqltips.com/sqlservertip/2304/how-to-identify-microsoft-sql-server-memory-bottlenecks/
  - Detect SQL Server CPU Pressure: https://www.mssqltips.com/sqlservertip/2890/detect-sql-server-cpu-pressure/

Safety:
  Read-only. No configuration, schema, or data changes are made.
================================================================================================
*/
SET NOCOUNT ON;

DECLARE @LowAvailableMemoryPct decimal(5,2) = 5.0; --Percentage of server physiocal memory available below which the script flags memory for review
DECLARE @RunnableTasksWarning int = 1; -- Scheduler runnable-task threshold used to identify possible CPU/scheduler pressure.


PRINT '1 - Total/available physical memory and a simple low-memory flag';

SELECT CASE WHEN available_physical_memory_kb * 100.0 / NULLIF(total_physical_memory_kb, 0) < @LowAvailableMemoryPct THEN 'WARNING' ELSE 'OK' END AS status,
	   CONVERT(decimal(18,2), total_physical_memory_kb / 1024.0) AS server_memory_mb,
	   CONVERT(decimal(18,2), available_physical_memory_kb / 1024.0) AS available_memory_mb,
       CONVERT(decimal(6,2), available_physical_memory_kb * 100.0 / NULLIF(total_physical_memory_kb, 0)) AS available_memory_pct, system_memory_state_desc
FROM sys.dm_os_sys_memory;


PRINT '2 - SQL Server process memory utilization and low-memory flags';

SELECT CASE WHEN process_physical_memory_low = 1 OR process_virtual_memory_low = 1 THEN 'WARNING' ELSE 'OK' END AS status,
       CONVERT(decimal(18,2), physical_memory_in_use_kb / 1024.0) AS sql_memory_in_use_mb, memory_utilization_percentage,
       process_physical_memory_low, process_virtual_memory_low
FROM sys.dm_os_process_memory;


PRINT '3 - Average/max runnable tasks and active worker information for visible online schedulers';

SELECT CASE WHEN MAX(runnable_tasks_count) >= @RunnableTasksWarning THEN 'REVIEW' ELSE 'OK' END AS status,
	   COUNT(*) AS visible_online_schedulers, CONVERT(decimal(10,2), AVG(CONVERT(decimal(18,2), current_tasks_count))) AS avg_current_tasks,
	   CONVERT(decimal(10,2), AVG(CONVERT(decimal(18,2), runnable_tasks_count))) AS avg_runnable_tasks,
	   MAX(runnable_tasks_count) AS max_runnable_tasks, SUM(active_workers_count) AS active_workers, SUM(pending_disk_io_count) AS pending_disk_io
FROM sys.dm_os_schedulers
WHERE status = N'VISIBLE ONLINE';
