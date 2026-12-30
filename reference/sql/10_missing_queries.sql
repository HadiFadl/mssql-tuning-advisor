-- SQL Server 2022 | server_optional | Lab draft. No configuration changes.
-- Bind as typed parameters: @object_id int
-- Reconcile with 09 within one sample epoch. A hash match is only a clue.
SELECT d.object_id, d.index_handle, g.index_group_handle AS group_handle,
       q.query_hash, q.query_plan_hash, q.user_seeks, q.user_scans,
       q.avg_total_user_cost, q.avg_user_impact
FROM sys.dm_db_missing_index_details AS d
JOIN sys.dm_db_missing_index_groups AS g ON g.index_handle = d.index_handle
JOIN sys.dm_db_missing_index_group_stats_query AS q ON q.group_handle = g.index_group_handle
WHERE d.database_id = DB_ID() AND d.object_id = @object_id;
