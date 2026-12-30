-- SQL Server 2022 | database_optional | Lab draft. No configuration changes.
-- Bind as typed parameters: @query_id bigint
-- SQL Server 2022+ only. Keep child costs at query grain before any rollup.
SELECT parent_query_id, dispatcher_plan_id, query_variant_query_id
FROM sys.query_store_query_variant
WHERE parent_query_id = @query_id OR query_variant_query_id = @query_id;
