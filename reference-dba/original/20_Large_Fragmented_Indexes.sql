/*
================================================================================================
SQL Server DBA Daily Checklist
Script: 20_Large_Fragmented_Indexes.sql
Check: Large Fragmented Indexes

Purpose:
  Returns rowstore indexes whose page count and logical fragmentation exceed configurable thresholds. It is an exception report, not an automatic maintenance script.

How to run:
  Open in SSMS and execute as-is. Any configurable values are declared below with defaults.

Parameters:
  @MinimumPageCount int = 1000 -- Minimum number of pages an index must contain before fragmentation is considered. 1000 Pages means approximately 7.8 MB this means ignoring small indexes
  @MinimumFragmentation decimal(5,2) = 20.0 -- Minimum fragmentation percentage required before index is returned. 20.0 means that indexes below 20% fragmentation are ignored
  @ScanMode sysname = N'LIMITED' -- Available options: LIMITED, SAMPLED, DETAILED
								 -- LIMITED: fastest and least expensive; appropriate deafult for routine check
								 -- SAMPLED: estimates statistics using a sample of pages
								 -- DETAILED: scans all relevant pages and is the most expensive
  @Top int = 100 -- Maximum number of fragmented indexes to return. 0 means returning all indexes.

What it shows:
  -1- Schema/table/index, index type, partition, page count, size MB, logical fragmentation, page density (when returned by the selected scan mode), record count, and fill factor.

DBA notes:
  - The referenced examples use sys.dm_db_index_physical_stats and show fragmentation/page-density/page-count columns.
  - LIMITED is the default here because it is a lighter first pass for a daily checklist; use SAMPLED or DETAILED deliberately.
  - Page density is returned when available. It is NULL with the default LIMITED scan mode; use SAMPLED or DETAILED when page-density information is specifically required.
  - Do not rebuild an index solely because it appears in this report. Consider workload, scans, page density, and maintenance cost.

References / further reading:
  - Index Fragmentation Report in SQL Server: https://www.mssqltips.com/sqlservertip/1708/index-fragmentation-report-in-sql-server/
  - SQL Server Index Fragmentation Overview: https://www.mssqltips.com/sqlservertip/4331/sql-server-index-fragmentation-overview/

Safety:
  Read-only. No configuration, schema, or data changes are made.
================================================================================================
*/
SET NOCOUNT ON;

DECLARE @MinimumPageCount int = 1000; -- Minimum number of pages an index must contain before fragmentation is considered.
DECLARE @MinimumFragmentation decimal(5,2) = 20.0; -- Minimum fragmentation percentage required before index is returned.
DECLARE @ScanMode nvarchar(255) = N'LIMITED'; -- Available options: LIMITED, SAMPLED, DETAILED
DECLARE @Top int = 100; -- Maximum number of fragmented indexes to return.

SET @ScanMode = UPPER(@ScanMode);
IF @ScanMode NOT IN (N'LIMITED', N'SAMPLED', N'DETAILED')
BEGIN
    RAISERROR('@ScanMode must be LIMITED, SAMPLED, or DETAILED.', 16, 1);
    RETURN;
END;

;WITH frag AS (
 SELECT ips.object_id, ips.index_id, ips.partition_number, ips.index_type_desc,
        ips.avg_fragmentation_in_percent, ips.avg_page_space_used_in_percent,
        ips.page_count, ips.record_count
 FROM sys.dm_db_index_physical_stats(DB_ID(), NULL, NULL, NULL, @ScanMode) AS ips
 WHERE ips.index_id > 0 AND ips.alloc_unit_type_desc = N'IN_ROW_DATA'
						   AND (ips.index_level = 0 OR ips.index_level IS NULL)
                           AND ips.page_count >= @MinimumPageCount
                           AND ips.avg_fragmentation_in_percent >= @MinimumFragmentation
)
SELECT TOP (CASE WHEN @Top <= 0 THEN 2147483647 ELSE @Top END)
    DB_NAME() AS database_name, s.name AS schema_name, t.name AS table_name, 
	i.name AS index_name, f.index_type_desc, f.partition_number, f.page_count,
    CONVERT(decimal(18,2), f.page_count * 8.0 / 1024) AS size_mb,
    CONVERT(decimal(6,2), f.avg_fragmentation_in_percent) AS fragmentation_pct,
    CONVERT(decimal(6,2), f.avg_page_space_used_in_percent) AS avg_page_space_used_pct,
    f.record_count, i.fill_factor,
    CASE i.is_unique WHEN 1 THEN 'YES' ELSE 'NO' END AS unique_index
FROM frag AS f INNER JOIN sys.tables AS t  ON t.object_id = f.object_id
			   INNER JOIN sys.schemas AS s ON s.schema_id = t.schema_id
			   INNER JOIN sys.indexes AS i ON i.object_id = f.object_id AND i.index_id = f.index_id
WHERE t.is_ms_shipped = 0 AND t.is_memory_optimized = 0 AND i.type IN (1,2) AND i.is_disabled = 0 AND i.is_hypothetical = 0
ORDER BY f.avg_fragmentation_in_percent DESC, f.page_count DESC;
