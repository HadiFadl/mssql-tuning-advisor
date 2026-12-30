-- SQL Server 2022 | sensitive_opt_in | Lab draft. No configuration changes.
-- Bind as typed parameters: @plan_id bigint, @limit_bytes int
-- Plan XML can contain credentials, names, literal and compiled values.
-- Local memory only. No raw logging, persistence, browser or provider output.
SELECT plan_id, query_id, DATALENGTH(query_plan) AS byte_count,
       CASE WHEN DATALENGTH(query_plan) BETWEEN 1 AND @limit_bytes
            THEN query_plan END AS local_plan
FROM sys.query_store_plan
WHERE plan_id = @plan_id;
