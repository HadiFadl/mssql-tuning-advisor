-- SQL Server 2022 | base | Lab draft. No configuration changes.
-- Bind as typed parameters: none
SELECT CONVERT(int, SERVERPROPERTY(N'ProductMajorVersion')) AS engine_major,
       CONVERT(nvarchar(128), SERVERPROPERTY(N'ProductVersion')) AS engine_build,
       CONVERT(nvarchar(128), SERVERPROPERTY(N'Edition')) AS edition,
       d.database_id, d.compatibility_level, d.is_read_only, d.state_desc,
       d.is_query_store_on, d.group_database_id,
       SYSUTCDATETIME() AS observed_utc
FROM sys.databases AS d
WHERE d.database_id = DB_ID();
