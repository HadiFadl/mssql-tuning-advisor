-- SQL Server 2022 | database | Lab draft. No configuration changes.
-- Bind as typed parameters: @interval_id bigint
-- Single complete interval on a standalone database. Fetch waits separately.
-- SQL 2022 uses plan_type_desc. Use a separate 2019 projection without that field.
WITH a AS (
    SELECT rs.plan_id, rs.runtime_stats_interval_id AS interval_id, rs.execution_type,
           SUM(rs.count_executions) AS calls,
           SUM(rs.avg_cpu_time * CONVERT(float, rs.count_executions)) / 1000.0 AS cpu_ms,
           SUM(rs.avg_duration * CONVERT(float, rs.count_executions)) / 1000.0 AS duration_ms,
           SUM(rs.avg_logical_io_reads * CONVERT(float, rs.count_executions)) AS read_pages
    FROM sys.query_store_runtime_stats AS rs
    WHERE rs.runtime_stats_interval_id = @interval_id
    GROUP BY rs.plan_id, rs.runtime_stats_interval_id, rs.execution_type
)
SELECT a.interval_id, a.plan_id, p.query_id, q.context_settings_id, q.object_id,
       q.query_hash, p.query_plan_hash, p.is_forced_plan, p.plan_type_desc,
       a.execution_type, a.calls, a.cpu_ms, a.duration_ms, a.read_pages
FROM a
LEFT JOIN sys.query_store_plan AS p ON p.plan_id = a.plan_id
LEFT JOIN sys.query_store_query AS q ON q.query_id = p.query_id;
