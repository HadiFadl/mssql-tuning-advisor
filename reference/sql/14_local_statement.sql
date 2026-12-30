-- SQL Server 2022 | sensitive_opt_in | Lab draft. No configuration changes.
-- Bind as typed parameters: @query_id bigint, @limit_bytes int
-- Separate server-level rights and explicit local processing approval required.
-- Text can contain secrets. Redact and parse in worker memory. Fail closed.
SELECT q.query_id, DATALENGTH(t.query_sql_text) AS byte_count,
       CASE WHEN DATALENGTH(t.query_sql_text) BETWEEN 1 AND @limit_bytes
            THEN t.query_sql_text END AS local_statement
FROM sys.query_store_query AS q
JOIN sys.query_store_query_text AS t ON t.query_text_id = q.query_text_id
WHERE q.query_id = @query_id;
