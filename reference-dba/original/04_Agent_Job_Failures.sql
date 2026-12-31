/*
================================================================================================
SQL Server DBA Daily Checklist
Script: 04_Agent_Job_Failures.sql
Check: SQL Agent Job Failures

Purpose:
  Returns failed, canceled, and optionally retried SQL Agent history rows during the review window. Step-level failures are included so the output shows where a job actually failed.

How to run:
  Open in SSMS and execute as-is. Any configurable values are declared below with defaults.

Parameters:
  @HoursBack int = 24 -- Search over the last 24 hours log by default
  @IncludeRetries bit = 0 -- If set to 1 the result will include steps that entered retry status

What it shows:
  -1- Job name, job/step record type, step ID/name, run date/time, duration, severity, and message.
    - Failed job outcome rows as well as failed step rows.

DBA notes:
  - A job can contain a failed step and still finish successfully if its workflow handles the error; review the job logic before treating every failed step as an incident.
  - Agent history retention settings determine how far back this script can see.

References / further reading:
  - Failed SQL Server Agent Jobs: https://www.mssqltips.com/sqlservertip/1054/failed-sql-server-agent-jobs/
  - Querying SQL Server Agent Job History Data: https://www.mssqltips.com/sqlservertip/2850/querying-sql-server-agent-job-history-data/

Safety:
  Read-only. No configuration, schema, or data changes are made.
================================================================================================
*/
SET NOCOUNT ON;

DECLARE @HoursBack int = 24; -- Search over the last 24 hours log by default
DECLARE @IncludeRetries bit = 0; -- If set to 1 the result will include steps that entered retry status

SELECT job.name AS job_name,
    CASE WHEN hist.step_id = 0 THEN 'JOB' ELSE 'STEP' END AS history_level, hist.step_id, hist.step_name, msdb.dbo.agent_datetime(hist.run_date, hist.run_time) AS run_datetime,
    CASE hist.run_status WHEN 0 THEN 'FAILED' WHEN 2 THEN 'RETRY' WHEN 3 THEN 'CANCELED' ELSE CONVERT(varchar(10), hist.run_status) END AS run_status,
    hist.run_duration AS run_duration_hhmmss,
    (hist.run_duration / 10000) * 3600 + ((hist.run_duration % 10000) / 100) * 60 + (hist.run_duration % 100) AS run_duration_seconds,
    hist.sql_severity, hist.server, hist.message
FROM  msdb.dbo.sysjobhistory AS hist INNER JOIN msdb.dbo.sysjobs AS job ON job.job_id = hist.job_id
WHERE hist.run_date > 0 AND msdb.dbo.agent_datetime(hist.run_date, hist.run_time) >= DATEADD(HOUR, -@HoursBack, GETDATE())
	  AND (hist.run_status IN (0, 3) -- Failure and cancellation
	  OR (@IncludeRetries = 1 AND hist.run_status = 2)) -- Show retries if @IncludeRetries is set equal to 1
ORDER BY run_datetime DESC, job.name, hist.step_id;
