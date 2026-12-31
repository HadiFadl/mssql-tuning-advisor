/*
================================================================================================
SQL Server DBA Daily Checklist
Script: 08_File_Autogrowth.sql
Check: Database File Autogrowth

Purpose:
  Reviews data and log file growth settings across the instance. The goal is to find disabled growth, percentage growth, or fixed growth values that deserve a second look.

How to run:
  Open in SSMS and execute as-is. Any configurable values are declared below with defaults.

Parameters:
  @SmallGrowthMB int = 64 -- Fixed-size autogrowth increments below 64 MB are considered unusually small and are flagged for review
  @LargeGrowthMB int = 4096 -- Fixed-size autogrowth increments above 4096 MB (4 GB) are flagged for review. This does not automatically mean they are wrong; 4+ GB incremental can be completely reasonable for a very large database.
  @ShowOnlyReview bit = 0 -- If set to 1, the results only includes flagged files

What it shows:
  -1- Database/file name and type, current file size, growth setting, and max size.
    - A simple status that flags no-growth, percentage growth, and unusually small or large fixed growth values.

DBA notes:
  - The thresholds are review aids, not universal best practices. File growth should be sized for the workload and storage latency.
  - Pre-sizing files is preferred; autogrowth is a safety net, not routine capacity management.

References / further reading:
  - SQL Server File and Filegroup Space Usage - Part 1: https://www.mssqltips.com/sqlservertip/6387/sql-server-file-and-filegroup-space-usage-part-1/

Safety:
  Read-only. No configuration, schema, or data changes are made.
================================================================================================
*/
SET NOCOUNT ON;

DECLARE @SmallGrowthMB int = 64; -- Fixed-size autogrowth increments below 64 MB are considered unusually small and are flagged for review
DECLARE @LargeGrowthMB int = 4096; -- Fixed-size autogrowth increments above 4096 MB (4 GB) are flagged for review.
DECLARE @ShowOnlyReview bit = 0; -- If set to 1, the results only includes flagged files

;WITH files AS
(SELECT files.database_id,
        files.file_id,
        files.name,
        files.type_desc,
        files.physical_name,
        files.size * 8.0 / 1024 AS size_mb,
        files.is_percent_growth,
        files.growth,
        CASE WHEN files.is_percent_growth = 0 THEN files.growth * 8.0 / 1024 END AS growth_mb,
        CASE WHEN files.max_size = -1 THEN NULL  ELSE files.max_size * 8.0 / 1024 END AS max_size_mb
 FROM sys.master_files AS files
 WHERE files.type IN (0,1)
)
, checked AS (
 SELECT *,  CASE WHEN growth = 0 THEN 'CRITICAL'
				 WHEN is_percent_growth = 1 THEN 'WARNING'
				 WHEN growth_mb < @SmallGrowthMB THEN 'WARNING'
				 WHEN growth_mb > @LargeGrowthMB THEN 'REVIEW' ELSE 'OK' END AS status
 FROM files)

SELECT status, DB_NAME(database_id) AS database_name, name AS logical_file_name, type_desc,
    physical_name, CONVERT(decimal(18,2), size_mb) AS file_size_mb,  
	CASE WHEN is_percent_growth = 1 THEN CONVERT(varchar(20), growth) + '%' ELSE CONVERT(varchar(30), CONVERT(decimal(18,2), growth_mb)) + ' MB' END AS growth_setting,
    CASE WHEN max_size_mb IS NULL   THEN 'Unlimited'  ELSE CONVERT(varchar(30), CONVERT(decimal(18,2), max_size_mb)) + ' MB' END AS max_size
FROM checked
WHERE @ShowOnlyReview = 0 OR status <> 'OK'
ORDER BY status, database_name, file_id;
