/*
================================================================================================
SQL Server DBA Daily Checklist
Script: 11_Long_Running_Requests.sql
Check: Long-Running Requests

Purpose:
  Lists active user requests that have been executing longer than a configurable number of minutes.

How to run:
  Open in SSMS and execute as-is. Any configurable values are declared below with defaults.

Parameters:
  @MinutesRunning int = 15 -- Minimum elapsed execution time before an active request is returned. Using 15 as default parameter will make all requests executing for less than 15 minutes ignored.

What it shows:
  - Session/login/application information, elapsed and CPU time, reads/writes, current wait, percent complete, estimated completion, and current SQL statement.

DBA notes:
  - Long-running is workload-specific. A 15-minute reporting query may be normal while a 15-minute OLTP request may be a serious problem.
  - percent_complete and estimated_completion_time are only populated for commands that SQL Server knows how to estimate.

References / further reading:
  - Understanding and Using SQL Server sys.dm_exec_requests: https://www.mssqltips.com/sqlservertip/5521/understanding-and-using-sql-server-sysdmexecrequests/

Safety:
  Read-only. No configuration, schema, or data changes are made.
================================================================================================
*/
SET NOCOUNT ON;

DECLARE @MinutesRunning int = 15; -- Minimum elapsed execution time before an active request is returned.

SELECT req.session_id, DB_NAME(req.database_id) AS database_name, ss.login_name, ss.host_name, ss.program_name, req.status,
       req.command, req.start_time, req.total_elapsed_time / 60000 AS elapsed_minutes, req.cpu_time / 1000 AS cpu_seconds,
	   req.reads, req.writes, req.logical_reads, req.wait_type, req.wait_time / 1000 AS wait_seconds, req.blocking_session_id,
	   CONVERT(decimal(6,2), req.percent_complete) AS percent_complete,
       CASE WHEN req.estimated_completion_time > 0 THEN DATEADD(SECOND, req.estimated_completion_time / 1000, GETDATE()) END AS estimated_completion_time,
       SUBSTRING(txt.text, (req.statement_start_offset / 2) + 1, ((CASE req.statement_end_offset WHEN -1 THEN DATALENGTH(txt.text) ELSE req.statement_end_offset END - req.statement_start_offset) / 2) + 1) AS running_statement
FROM sys.dm_exec_requests AS req INNER JOIN sys.dm_exec_sessions AS ss ON ss.session_id = req.session_id
							     OUTER APPLY sys.dm_exec_sql_text(req.sql_handle) AS txt
WHERE ss.is_user_process = 1 AND req.session_id <> @@SPID AND req.total_elapsed_time >= @MinutesRunning * 60000
ORDER BY req.total_elapsed_time DESC;
