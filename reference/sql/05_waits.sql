-- SQL Server 2022 | database_optional | Lab draft. No configuration changes.
-- Bind as typed parameters: @interval_id bigint
-- Never join these rows directly to runtime rows to compute query totals.
SELECT plan_id, runtime_stats_interval_id AS interval_id, execution_type,
       wait_category, MAX(wait_category_desc) AS category_name,
       SUM(total_query_wait_time_ms) AS wait_ms
FROM sys.query_store_wait_stats
WHERE runtime_stats_interval_id = @interval_id
GROUP BY plan_id, runtime_stats_interval_id, execution_type, wait_category;
