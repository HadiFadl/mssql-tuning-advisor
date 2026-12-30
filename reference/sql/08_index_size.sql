-- SQL Server 2022 | database_optional | Lab draft. No configuration changes.
-- Bind as typed parameters: @object_id int
-- Use with the target's specific metadata and partition-statistics permissions.
SELECT object_id, index_id, partition_number, row_count, used_page_count,
       reserved_page_count, reserved_page_count * CONVERT(bigint,8192) AS reserved_bytes
FROM sys.dm_db_partition_stats
WHERE object_id = @object_id;
