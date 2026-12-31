/*
================================================================================================
SQL Server DBA Daily Checklist
Script: 13_Recent_Deadlocks.sql
Check: Recent Deadlocks

Purpose:
  Reads xml_deadlock_report events already captured by the built-in system_health Extended Events session and returns recent deadlock graphs.

How to run:
  Open in SSMS and execute as-is. Any configurable values are declared below with defaults.

Parameters:
  @HoursBack int = 24 -- Controls the time window (in hours) used when reading deadlock events from the system_health extended events session.

What it shows:
  -1- UTC deadlock timestamp and XML deadlock graph.

DBA notes:
  - system_health is enabled by default on normal SQL Server installations, so a separate trace or Profiler session is not required.
  - The ring buffer is finite. An empty 24-hour result does not prove that no deadlock occurred if the buffer has rolled over.
  - Open the XML value in SSMS to inspect the deadlock graph details.
  - To visualzie the deadlock graph open the xml and save it as .xdl file, then open it using SSMS again

References / further reading:
  - Using Extended Events to Troubleshoot SQL Server Issues: https://www.mssqltips.com/sqlservertip/2369/using-extended-events-to-troubleshoot-sql-server-issues/
  - Monitor Deadlocks in SQL Server with system_health Extended Events: https://www.mssqltips.com/sqlservertip/6430/monitor-deadlocks-in-sql-server-with-systemhealth-extended-events/

Safety:
  Read-only. No configuration, schema, or data changes are made.
================================================================================================
*/
SET NOCOUNT ON;

DECLARE @HoursBack int = 24; -- Controls the time window used when reading deadlock events

;WITH system_health AS (
    SELECT CONVERT(xml, targets.target_data) AS target_data
    FROM sys.dm_xe_sessions AS xes
    JOIN sys.dm_xe_session_targets AS targets
        ON targets.event_session_address = xes.address
    WHERE xes.name = N'system_health'
      AND targets.target_name = N'ring_buffer'
)
, deadlocks AS (
    SELECT evt.event_data.value('@timestamp','datetime2') AS deadlock_time_utc,
           evt.event_data.query('(data/value/deadlock)[1]') AS deadlock_graph
    FROM system_health  CROSS APPLY target_data.nodes('RingBufferTarget/event[@name="xml_deadlock_report"]') AS evt(event_data)
)
SELECT deadlock_time_utc, deadlock_graph
FROM deadlocks
WHERE deadlock_time_utc >= DATEADD(HOUR, -@HoursBack, SYSUTCDATETIME())
ORDER BY deadlock_time_utc DESC;
