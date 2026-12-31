/*
================================================================================================
SQL Server DBA Daily Checklist
Script: 06_Volume_Free_Space.sql
Check: Volume Free Space

Purpose:
  Reports free space for volumes that contain SQL Server database files and shows how much database-file space is allocated on each volume.

How to run:
  Open in SSMS and execute as-is. Any configurable values are declared below with defaults.

Parameters:
  @WarningFreePct decimal(5,2) = 15.0 -- A disk volume with less than 15% free space is classified as "WARNING"
  @CriticalFreePct decimal(5,2) = 8.0 -- A disk volume with less than 15% free space is classified as "CRITICAL"
  @ShowAll bit = 1 -- If set to 1 even healthy volumes will appear in the results

What it shows:
  -1- Volume mount point/name, total and free GB, free percentage, SQL file count, and allocated SQL file GB.
    - CRITICAL/WARNING/OK status based on free-space percentage passed as parameters.

DBA notes:
  - sys.dm_os_volume_stats only reports volumes visible through SQL Server database files. It is not a general-purpose inventory of every drive on the host.
  - A percentage-only threshold may not fit very large or very small volumes; adjust it for the environment.

References / further reading:
  - How To Check Disk Space in SQL Server: https://www.mssqltips.com/sqlservertip/6731/how-to-check-disk-space-in-sql-server/
  - SQL Server File and Filegroup Space Usage - Part 1: https://www.mssqltips.com/sqlservertip/6387/sql-server-file-and-filegroup-space-usage-part-1/

Safety:
  Read-only. No configuration, schema, or data changes are made.
================================================================================================
*/
SET NOCOUNT ON;

DECLARE @WarningFreePct decimal(5,2) = 15.0; -- A disk volume with less than 15% free space is classified as "WARNING"
DECLARE @CriticalFreePct decimal(5,2) = 8.0; -- A disk volume with less than 15% free space is classified as "CRITICAL"
DECLARE @ShowAll bit = 1; -- If set to 1 even healthy volumes will appear in the results

;WITH volume_files AS
(SELECT vstats.volume_mount_point,
        vstats.logical_volume_name,
        vstats.total_bytes,
        vstats.available_bytes,
        mfiles.size * 8.0 / 1024 / 1024 AS sql_file_size_gb
 FROM sys.master_files AS mfiles CROSS APPLY sys.dm_os_volume_stats(mfiles.database_id, mfiles.file_id) AS vstats
)
, volume_rollup AS (
 SELECT volume_mount_point,
        logical_volume_name,
        MAX(total_bytes) AS total_bytes,
        MAX(available_bytes) AS available_bytes,
        COUNT(*) AS sql_file_count,
        SUM(sql_file_size_gb) AS sql_file_size_gb
  FROM volume_files
  GROUP BY volume_mount_point, logical_volume_name
)
SELECT CASE WHEN available_bytes * 100.0 / NULLIF(total_bytes, 0) < @CriticalFreePct THEN 'CRITICAL'
            WHEN available_bytes * 100.0 / NULLIF(total_bytes, 0) < @WarningFreePct THEN 'WARNING'
            ELSE 'OK' END AS status,
    volume_mount_point, logical_volume_name,
    CONVERT(decimal(12,2), total_bytes / 1073741824.0) AS total_gb,
    CONVERT(decimal(12,2), available_bytes / 1073741824.0) AS free_gb,
    CONVERT(decimal(5,2), available_bytes * 100.0 / NULLIF(total_bytes, 0)) AS free_pct,
    sql_file_count, CONVERT(decimal(12,2), sql_file_size_gb) AS sql_file_size_gb
FROM volume_rollup
WHERE available_bytes * 100.0 / NULLIF(total_bytes, 0) < @CriticalFreePct 
   OR available_bytes * 100.0 / NULLIF(total_bytes, 0) < @WarningFreePct 
   OR @ShowAll = 1
ORDER BY free_pct, volume_mount_point;
