/*
================================================================================================
SQL Server DBA Daily Checklist
Script: 01_Instance_Uptime.sql
Check: Instance Uptime

Purpose:
  Shows when the SQL Server service last started. A restart that does not line up with a planned patch or failover window is worth checking.

How to run:
  Open in SSMS and execute as-is. Any configurable values are declared below with defaults.

Parameters:
  None. Run the script as-is.

What it shows:
  -1- SQL Server start time from sys.dm_os_sys_info.
    - tempdb create time as a second restart indicator.
    - Server/instance identity, build, edition, and calculated uptime.

DBA notes:
  - Most in-memory DMVs are reset at service restart, so performance history may only cover the current uptime.
  - tempdb is recreated when SQL Server starts, which makes its create_date a useful cross-check.

References / further reading:
  - Find Last Restart of SQL Server: https://www.mssqltips.com/sqlservertip/2501/find-last-restart-of-sql-server/

Safety:
  Read-only. No configuration, schema, or data changes are made.
================================================================================================
*/
SET NOCOUNT ON;

SELECT @@SERVERNAME AS server_name,
    CONVERT(sysname, SERVERPROPERTY('MachineName')) AS machine_name,
    CONVERT(sysname, SERVERPROPERTY('InstanceName')) AS instance_name,
    CONVERT(varchar(30), SERVERPROPERTY('ProductVersion')) AS product_version,
    CONVERT(varchar(30), SERVERPROPERTY('ProductLevel')) AS product_level,
    CONVERT(nvarchar(128), SERVERPROPERTY('Edition')) AS edition,
    info.sqlserver_start_time,
    db.create_date AS tempdb_create_time,
    DATEDIFF(DAY, info.sqlserver_start_time, GETDATE()) AS uptime_days,
    DATEDIFF(HOUR, info.sqlserver_start_time, GETDATE()) AS uptime_hours
FROM sys.dm_os_sys_info AS info CROSS JOIN (SELECT create_date FROM sys.databases WHERE name = N'tempdb') AS db;
