/*
================================================================================================
SQL Server DBA Daily Checklist
Script: 10_Current_Blocking.sql
Check: Current Blocking

Purpose:
  Shows requests that are waiting on another session right now, together with session details and the SQL statement for the blocked request.

How to run:
  Open in SSMS and execute as-is. Any configurable values are declared below with defaults.

Parameters:
  None. Run the script as-is.

What it shows:
  -1- Blocked and blocking session IDs.
    - Wait type, wait duration, resource description, database, login/host/program, and blocked SQL statement.

DBA notes:
  - Negative blocking session IDs can have special meanings in SQL Server; do not assume every blocker is a normal user SPID.
  - Use the output to investigate. Do not automatically KILL a blocking session without understanding the transaction and application impact.

References / further reading:
  - Identify the Cause of SQL Server Blocking: https://www.mssqltips.com/sqlservertip/2927/identify-the-cause-of-sql-server-blocking/

Safety:
  Read-only. No configuration, schema, or data changes are made.
================================================================================================
*/
SET NOCOUNT ON;

SELECT
    wt.session_id AS blocked_session_id, wt.blocking_session_id, DB_NAME(req.database_id) AS database_name, sess.login_name, sess.host_name, sess.program_name, blk.login_name AS blocker_login_name,
    blk.host_name AS blocker_host_name, wt.wait_type, wt.wait_duration_ms / 1000 AS wait_seconds, wt.resource_description, req.wait_resource,
    SUBSTRING(txt.text, (req.statement_start_offset / 2) + 1, ((CASE req.statement_end_offset WHEN -1 THEN DATALENGTH(txt.text) ELSE req.statement_end_offset END - req.statement_start_offset) / 2) + 1) AS blocked_statement
FROM sys.dm_os_waiting_tasks AS wt LEFT JOIN sys.dm_exec_requests AS req  ON req.session_id = wt.session_id
								   LEFT JOIN sys.dm_exec_sessions AS sess  ON sess.session_id = wt.session_id
								   LEFT JOIN sys.dm_exec_sessions AS blk ON blk.session_id = wt.blocking_session_id
								   OUTER APPLY sys.dm_exec_sql_text(req.sql_handle) AS txt
WHERE wt.blocking_session_id IS NOT NULL AND wt.blocking_session_id <> 0
ORDER BY wt.wait_duration_ms DESC, wt.session_id;
