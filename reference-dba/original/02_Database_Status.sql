/*
================================================================================================
SQL Server DBA Daily Checklist
Script: 02_Database_Status.sql
Check: Database Status

Purpose:
  Lists database state and access settings, with the conditions most likely to need DBA attention sorted first. 
  When a database is not online it is considered as a critical issue, when a database access is changed to single user or its the auto close property is set to ON and it may shutdown as soon the last user disconnets, this should raise a warning.
  You are free to edit this script (the subquery) to add more conditions which depends on your situation, sometimes auto shrink property requires more attention for a dba.

How to run:
  Open in SSMS and execute as-is. Any configurable values are declared below with defaults.

Parameters:
  @ShowOnlyProblems bit = 1 -- set to 0 to show normal databases

What it shows:
  -1- ONLINE/OFFLINE/RESTORING/SUSPECT and other state values.
    - MULTI_USER/SINGLE_USER/RESTRICTED_USER access mode.
    - Recovery model, read-only status, AUTO_CLOSE, and log reuse wait.

DBA notes:
  - A non-ONLINE database is not automatically an incident; restoring, log shipping, and database snapshots can be intentional.
  - AUTO_CLOSE is usually undesirable on server workloads but may be intentional in a small edge case.

References / further reading:
  - Methods to Determine the Status of a SQL Server Database: https://www.mssqltips.com/sqlservertip/1477/methods-to-determine-the-status-of-a-sql-server-database/

Safety:
  Read-only. No configuration, schema, or data changes are made.
================================================================================================
*/
SET NOCOUNT ON;

DECLARE @ShowOnlyProblems bit = 1; -- set to 0 to show normal databases

SELECT status, database_name, state_desc, user_access_desc, recovery_model_desc, log_reuse_wait_desc,
       CASE is_read_only WHEN 1 THEN 'YES' ELSE 'NO' END AS read_only,
       CASE is_auto_close_on WHEN 1 THEN 'YES' ELSE 'NO' END AS auto_close
FROM (SELECT CASE WHEN state_desc <> N'ONLINE' THEN 'CRITICAL' 
				  WHEN user_access_desc <> N'MULTI_USER' THEN 'WARNING' 
				  WHEN is_auto_close_on = 1 THEN 'WARNING'  
			 	  ELSE 'OK' END AS status,
             name AS database_name, state_desc, user_access_desc, recovery_model_desc, is_read_only, is_auto_close_on, log_reuse_wait_desc 
	  FROM sys.databases) db
WHERE @ShowOnlyProblems = 0 OR status <> 'OK'
ORDER BY status, database_name;
