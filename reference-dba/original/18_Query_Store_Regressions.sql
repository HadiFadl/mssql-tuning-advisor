/*
================================================================================================
SQL Server DBA Daily Checklist
Script: 18_Query_Store_Regressions.sql
Check: Query Store Regressions

Purpose:
  Compares average query duration in a recent Query Store window with an earlier baseline and returns queries whose recent average duration increased materially.

How to run:
  Open in SSMS and execute as-is. Any configurable values are declared below with defaults.

Parameters:
  @DatabaseName nvarchar(255) = NULL -- The database name to analyze. NULL means current database
  @RecentHours int = 4 -- Defines the recent performance window. 4 means the last four hours will be analyzed
  @BaselineHours int = 24 -- Defines how far back the baseline period extends. The value must be greater than @RecentHours. 4 and 24 values means that the last four hours will be compared with the precedings 20 hours.
  @MinExecutions int = 5 -- Minimum number of executions required in both periods before a query is considered.
  @RegressionFactor decimal(10,2) = 2.0 -- Determinhes how much slower the recent average duration must be relative to the baseline. 2.0 means that recent average duration must be at least twice the baseline average duration.
  @Top int = 25 -- Maximum number of regression candidates returned. By default, most significant 25 candidates are returned.

What it shows:
  -1- Query ID/text, recent vs. baseline execution counts and average duration, and calculated regression factor.

DBA notes:
  - Query Store runtime timestamps are UTC; the script uses SYSUTCDATETIME().
  - Averages can hide parameter-sensitive behavior and plan changes. Treat the result as a shortlist for investigation.
  - Query Store must be enabled and contain enough history in both windows.
  - The recent and baseline windows use Query Store runtime-statistics intervals. The boundaries therefore follow Query Store aggregation intervals rather than the exact execution time of every individual query.
  - If Query Store is READ_ONLY, historical data can still be queried, but recent runtime data may not be current if Query Store stopped capturing new information.

References / further reading:
  - Get Started with SQL Server Query Store: https://www.mssqltips.com/sqlservertip/11689/get-started-with-sql-server-query-store/
  - SQL Server Query Store for Query Performance History: https://www.mssqltips.com/sqlservertip/8114/sql-server-query-store-for-query-performance-history/
  - Query Store for Secondary Replicas: https://learn.microsoft.com/en-us/sql/relational-databases/performance/query-store-for-secondary-replicas
  - sys.database_query_store_options: https://learn.microsoft.com/en-us/sql/relational-databases/system-catalog-views/sys-database-query-store-options-transact-sql

Safety:
  Read-only. No configuration, schema, or data changes are made.
================================================================================================
*/
SET NOCOUNT ON;

DECLARE @DatabaseName nvarchar(255) = NULL; -- The database name to analyze.
DECLARE @RecentHours int = 4; -- Defines the recent performance window.
DECLARE @BaselineHours int = 24; -- Defines how far back the baseline period extends.
DECLARE @MinExecutions int = 5; -- Minimum number of executions required in both periods before a query is considered.
DECLARE @RegressionFactor decimal(10,2) = 2.0; -- Determinhes how much slower the recent average duration must be relative to the baseline.
DECLARE @Top int = 25; -- Maximum number of regression candidates returned.

IF @DatabaseName IS NULL SET @DatabaseName = DB_NAME();
IF DB_ID(@DatabaseName) IS NULL
BEGIN
    RAISERROR('Database not found.', 16, 1);
    RETURN;
END;
IF @BaselineHours <= @RecentHours
BEGIN
    RAISERROR('@BaselineHours must be greater than @RecentHours.', 16, 1);
    RETURN;
END;
IF @Top < 1 SET @Top = 25;

DECLARE @sql nvarchar(max) = N'';

SET @sql = N'
USE ' + QUOTENAME(@DatabaseName) + N';

DECLARE @QueryStoreState nvarchar(60);
DECLARE @ReadonlyReason int;

SELECT
    @QueryStoreState = actual_state_desc,
    @ReadonlyReason = readonly_reason
FROM sys.database_query_store_options;

IF @QueryStoreState IS NULL OR @QueryStoreState NOT IN (''READ_WRITE'', ''READ_ONLY'', ''READ_CAPTURE_SECONDARY'')
BEGIN
    PRINT ''Query Store is not available for analysis. Current state: '' + COALESCE(@QueryStoreState, ''UNKNOWN'');
    RETURN;
END;

IF @QueryStoreState = ''READ_ONLY''
BEGIN
    PRINT ''Warning: Query Store is READ_ONLY. Historical data can still be queried, but recent runtime statistics may not be current. Readonly reason: '' + CONVERT(varchar(20), ISNULL(@ReadonlyReason, 0));
END;

;WITH recent AS (
    SELECT p.query_id,
          SUM(rs.count_executions) AS executions,
          SUM(CONVERT(float, rs.avg_duration) * rs.count_executions) / NULLIF(SUM(rs.count_executions), 0) AS avg_duration_us
    FROM  sys.query_store_runtime_stats AS rs INNER JOIN sys.query_store_plan AS p ON p.plan_id = rs.plan_id
											  INNER JOIN sys.query_store_runtime_stats_interval AS rsi  ON rsi.runtime_stats_interval_id = rs.runtime_stats_interval_id
    WHERE rs.execution_type = 0  AND rsi.start_time >= DATEADD(HOUR, -' + CONVERT(varchar(10), @RecentHours) + N', SYSUTCDATETIME())
    GROUP BY p.query_id
)
, baseline AS (
    SELECT p.query_id, SUM(rs.count_executions) AS executions,
        SUM(CONVERT(float, rs.avg_duration) * rs.count_executions) / NULLIF(SUM(rs.count_executions), 0) AS avg_duration_us
    FROM sys.query_store_runtime_stats AS rs INNER JOIN sys.query_store_plan AS p ON p.plan_id = rs.plan_id
											 INNER JOIN sys.query_store_runtime_stats_interval AS rsi ON rsi.runtime_stats_interval_id = rs.runtime_stats_interval_id
    WHERE rs.execution_type = 0 AND rsi.start_time >= DATEADD(HOUR, -' + CONVERT(varchar(10), @BaselineHours) + N', SYSUTCDATETIME())
							    AND rsi.start_time < DATEADD(HOUR, -' + CONVERT(varchar(10), @RecentHours) + N', SYSUTCDATETIME())
    GROUP BY p.query_id
)
SELECT TOP (' + CONVERT(varchar(10), @Top) + N')
    r.query_id, r.executions AS recent_executions, CONVERT(decimal(18,2), r.avg_duration_us / 1000.0) AS recent_avg_ms,
    b.executions AS baseline_executions, CONVERT(decimal(18,2), b.avg_duration_us / 1000.0) AS baseline_avg_ms,
    CONVERT(decimal(10,2), r.avg_duration_us / NULLIF(b.avg_duration_us, 0)) AS regression_factor, qt.query_sql_text
FROM recent AS r INNER JOIN baseline AS b ON b.query_id = r.query_id
				 INNER JOIN sys.query_store_query AS q ON q.query_id = r.query_id
				 INNER JOIN sys.query_store_query_text AS qt ON qt.query_text_id = q.query_text_id
WHERE r.executions >= ' + CONVERT(varchar(10), @MinExecutions) + N' AND b.executions >= ' + CONVERT(varchar(10), @MinExecutions) + N'
																	AND r.avg_duration_us >= b.avg_duration_us * ' + CONVERT(varchar(30), @RegressionFactor) + N' 
																	AND qt.query_sql_text NOT LIKE N''%query_store_runtime_stats%''
ORDER BY regression_factor DESC, recent_avg_ms DESC;';

EXEC sys.sp_executesql @sql;
