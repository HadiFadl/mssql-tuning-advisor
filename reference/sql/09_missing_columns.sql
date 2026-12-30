-- SQL Server 2022 | server_optional | Lab draft. No configuration changes.
-- Bind as typed parameters: @object_id int
-- Normalize the column roles separately. No splitting of quoted column lists.
SELECT g.index_group_handle AS group_handle, d.index_handle, d.object_id,
       c.column_id, c.column_usage
FROM sys.dm_db_missing_index_details AS d
JOIN sys.dm_db_missing_index_groups AS g ON g.index_handle = d.index_handle
CROSS APPLY sys.dm_db_missing_index_columns(d.index_handle) AS c
WHERE d.database_id = DB_ID() AND d.object_id = @object_id;
