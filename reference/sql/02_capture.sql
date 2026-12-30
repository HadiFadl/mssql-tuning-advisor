-- SQL Server 2022 | database | Lab draft. No configuration changes.
-- Bind as typed parameters: none
SELECT actual_state_desc, desired_state_desc, readonly_reason,
       query_capture_mode_desc, wait_stats_capture_mode_desc,
       interval_length_minutes, current_storage_size_mb, max_storage_size_mb,
       data_flush_interval_seconds, stale_query_threshold_days
FROM sys.database_query_store_options;
