-- SQL Server 2022 | database | Lab draft. No configuration changes.
-- Bind as typed parameters: @from_utc datetimeoffset(7), @to_utc datetimeoffset(7)
SELECT runtime_stats_interval_id AS interval_id, start_time, end_time
FROM sys.query_store_runtime_stats_interval
WHERE start_time >= @from_utc AND end_time <= @to_utc
  AND end_time <= SYSDATETIMEOFFSET()
ORDER BY start_time, runtime_stats_interval_id;
