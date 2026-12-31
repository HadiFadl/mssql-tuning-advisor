/*
================================================================================================
SQL Server DBA Daily Checklist
Script: 05_Agent_Long_Running_Jobs.sql
Check: Long-Running SQL Agent Jobs

Purpose:
  Finds SQL Agent jobs that are still executing and have exceeded a configurable runtime.

How to run:
  Open in SSMS and execute as-is. Any configurable values are declared below with defaults.

Parameters:
  @MinutesRunning int = 60 -- Minimum ammount of time an SQL agent job must currently have been executing before it is reported

What it shows:
  -1- Job name, start time, elapsed minutes, last executed step, next step by numeric sequence, and owner.

DBA notes:
  - The threshold is intentionally simple. Jobs with naturally different runtimes are better compared against their own history in a more advanced monitor.
  - The latest SQL Agent session is used so stale sysjobactivity rows from a previous Agent restart are ignored.
  - The next step is inferred as last_executed_step_id + 1. Jobs that use "Go to step" branching may execute a different step.

References / further reading:
  - Alerts for Long Running SQL Server Agent Jobs: https://www.mssqltips.com/sqlservertip/7853/alerts-for-long-running-sql-server-agent-jobs/

Safety:
  Read-only. No configuration, schema, or data changes are made.
================================================================================================
*/
SET NOCOUNT ON;

DECLARE @MinutesRunning int = 60; -- Minimum ammount of time an SQL agent job must currently have been executing before it is reported

;WITH agent_session AS
(SELECT MAX(session_id) AS session_id
 FROM msdb.dbo.syssessions
)
, 
running_jobs AS (
 SELECT activity.job_id, 
		activity.start_execution_date, 
		activity.last_executed_step_id
 FROM   msdb.dbo.sysjobactivity AS activity INNER JOIN agent_session AS sess ON sess.session_id = activity.session_id
 WHERE  activity.start_execution_date IS NOT NULL 
        AND activity.stop_execution_date IS NULL
        AND activity.start_execution_date < DATEADD(MINUTE, -@MinutesRunning, GETDATE()))
SELECT
    job.name AS job_name,
    run.start_execution_date,
    DATEDIFF(MINUTE, run.start_execution_date, GETDATE()) AS minutes_running,
    run.last_executed_step_id,
    step.step_name AS next_step_by_sequence,
    SUSER_SNAME(job.owner_sid) AS job_owner
FROM running_jobs AS run INNER JOIN msdb.dbo.sysjobs AS job ON job.job_id = run.job_id
						 LEFT JOIN msdb.dbo.sysjobsteps AS step ON step.job_id = run.job_id AND step.step_id = ISNULL(run.last_executed_step_id, 0) + 1
ORDER BY minutes_running DESC, job.name;
