-- SQL Server 2022 | metadata | Lab draft. No configuration changes.
-- Bind as typed parameters: @object_id int
-- One approved object at a time. No filter literal, table name or SQL text.
SELECT i.object_id, i.index_id, i.type_desc, i.is_unique, i.is_primary_key,
       i.is_unique_constraint, i.is_disabled, i.is_hypothetical, i.has_filter,
       i.data_space_id, t.is_memory_optimized, t.temporal_type, t.modify_date,
       ic.index_column_id, ic.column_id, ic.key_ordinal, ic.is_descending_key,
       ic.is_included_column, ic.partition_ordinal, c.user_type_id, c.system_type_id,
       c.max_length, c.precision, c.scale, c.is_nullable, c.is_computed, c.collation_name
FROM sys.tables AS t
JOIN sys.indexes AS i ON i.object_id = t.object_id
LEFT JOIN sys.index_columns AS ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
LEFT JOIN sys.columns AS c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
WHERE t.object_id = @object_id AND t.is_ms_shipped = 0
ORDER BY i.index_id, ic.index_column_id;
