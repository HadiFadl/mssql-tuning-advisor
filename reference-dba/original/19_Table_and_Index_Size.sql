/*
================================================================================================
SQL Server DBA Daily Checklist
Script: 19_Table_and_Index_Size.sql
Check: Table and Index Size

Purpose:
  Shows approximate row counts and storage usage for user tables in the current database, including the space attributable to indexes.

How to run:
  Open in SSMS and execute as-is. Any configurable values are declared below with defaults.

Parameters:
  @Top int = 0 -- Maximum number of tables to display. 0 means all tables
  @MinimumSizeMB decimal(18,2) = 0 -- Minimum used size a table must have before including it. 0 means not size filter is added.

What it shows:
  -1- Schema/table name, approximate row count, index counts, data MB, index MB, used MB, reserved MB, and unused reserved MB.

DBA notes:
  - Row counts come from metadata and are approximate, which avoids COUNT(*) scans on large tables.
  - Index size being larger than table data is not automatically wrong; use workload/usage data before removing indexes.
  - Run this script in each database you want to review.

References / further reading:
  - Determining Space Used for All Tables in a SQL Server Database: https://www.mssqltips.com/sqlservertip/1177/determining-space-used-for-all-tables-in-a-sql-server-database/
  - SQL Server Row Count for All Tables in a Database: https://www.mssqltips.com/sqlservertip/2537/sql-server-row-count-for-all-tables-in-a-database/

Safety:
  Read-only. No configuration, schema, or data changes are made.
================================================================================================
*/
SET NOCOUNT ON;

DECLARE @Top int = 0; -- Maximum number of tables to display.
DECLARE @MinimumSizeMB decimal(18,2) = 0; -- Minimum used size a table must have before including it.

;WITH table_space AS (
 SELECT ps.object_id, SUM(CASE WHEN ps.index_id < 2 THEN ps.row_count ELSE 0 END) AS row_count,
        SUM(ps.reserved_page_count) AS reserved_pages, SUM(ps.used_page_count) AS used_pages,
        SUM(CASE WHEN ps.index_id < 2 THEN ps.in_row_data_page_count + ps.lob_used_page_count + ps.row_overflow_used_page_count
                 ELSE ps.lob_used_page_count + ps.row_overflow_used_page_count END) AS data_pages
 FROM sys.dm_db_partition_stats AS ps
 GROUP BY ps.object_id
)
, 
index_count AS(
 SELECT object_id, COUNT(*) AS index_count,
		SUM(CASE WHEN index_id > 1 THEN 1 ELSE 0 END) AS nonclustered_index_count,
        SUM(CASE WHEN is_disabled = 1 THEN 1 ELSE 0 END) AS disabled_index_count
 FROM sys.indexes
 WHERE index_id > 0 AND is_hypothetical = 0
 GROUP BY object_id
)
, 
sized AS (
 SELECT s.name AS schema_name, t.name AS table_name, ts.row_count,
        ISNULL(ic.index_count, 0) AS index_count,
		ISNULL(ic.nonclustered_index_count, 0) AS nonclustered_index_count,
        ISNULL(ic.disabled_index_count, 0) AS disabled_index_count,
        ts.data_pages * 8.0 / 1024 AS data_mb, (ts.used_pages - ts.data_pages) * 8.0 / 1024 AS index_mb,
        ts.used_pages * 8.0 / 1024 AS used_mb, ts.reserved_pages * 8.0 / 1024 AS reserved_mb,
        (ts.reserved_pages - ts.used_pages) * 8.0 / 1024 AS unused_mb
 FROM sys.tables AS t INNER JOIN sys.schemas AS s ON s.schema_id = t.schema_id
					  INNER JOIN table_space AS ts ON ts.object_id = t.object_id
					  LEFT JOIN index_count AS ic ON ic.object_id = t.object_id
 WHERE t.is_ms_shipped = 0 AND t.is_memory_optimized = 0
)
SELECT TOP (CASE WHEN @Top <= 0 THEN 2147483647 ELSE @Top END)
    DB_NAME() AS database_name, schema_name, table_name, row_count, index_count,
    nonclustered_index_count, disabled_index_count, CONVERT(decimal(18,2), data_mb) AS data_mb,
    CONVERT(decimal(18,2), index_mb) AS index_mb, CONVERT(decimal(18,2), used_mb) AS used_mb,
    CONVERT(decimal(18,2), reserved_mb) AS reserved_mb, CONVERT(decimal(18,2), unused_mb) AS unused_mb
FROM sized
WHERE used_mb >= @MinimumSizeMB
ORDER BY used_mb DESC, schema_name, table_name;
