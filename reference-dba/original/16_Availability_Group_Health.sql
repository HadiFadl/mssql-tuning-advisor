/*
================================================================================================
SQL Server DBA Daily Checklist
Script: 16_Availability_Group_Health.sql
Check: Availability Group Health

Purpose:
  Shows replica and database synchronization health for Always On Availability Groups, including send and redo queues.

How to run:
  Open in SSMS and execute as-is. Any configurable values are declared below with defaults.

Parameters:
  @WarningQueueMB decimal(18,2) = 512.0 -- If either the AG log send queue or redo queue reaches 512 MB, the eplica/database can be classified as "WARNING"
  @CriticalQueueMB decimal(18,2) = 2048.0 -- A send or redo queue reaching 2048 MB (2 GB) is classified as "CRITICAL"

What it shows:
  -1- AG/replica role and connection state.
    - Database synchronization state/health, suspended state, database state, log send queue, redo queue, and last commit time.
    - CRITICAL/WARNING/OK status using SQL Server health state plus queue thresholds.

DBA notes:
  - The WARNING/CRITICAL queue thresholds and the treatment of PARTIALLY_HEALTHY as CRITICAL are checklist classifications, not Microsoft-defined severity levels. Adjust them for the workload, RPO/RTO requirements, network capacity, and replica hardware.
  - For the most complete Availability Group view, run this script on the primary replica. When executed on a secondary replica, the dynamic-state DMVs primarily expose local replica state.

References / further reading:
  - Always On Availability Group Inventory and Monitoring Scripts Part 1: https://www.mssqltips.com/sqlservertip/5782/sql-server-alwayson-availability-groups-inventory-and-monitoring-scripts-part-1/
  - Always On Availability Groups Monitoring and Alerting - Part 2: https://www.mssqltips.com/sqlservertip/5794/sql-server-alwayson-availability-groups-monitoring-and-alerting-part-2/

Safety:
  Read-only. No configuration, schema, or data changes are made.
================================================================================================
*/
SET NOCOUNT ON;

DECLARE @WarningQueueMB decimal(18,2) = 512.0; -- If either the AG log send queue or redo queue reaches 512 MB, the eplica/database can be classified as "WARNING"
DECLARE @CriticalQueueMB decimal(18,2) = 2048.0; -- A send or redo queue reaching 2048 MB (2 GB) is classified as "CRITICAL"

IF CONVERT(int, SERVERPROPERTY('IsHadrEnabled')) <> 1
BEGIN
    PRINT 'Always On Availability Groups are not enabled on this instance.';
    RETURN;
END;

SELECT CASE WHEN ars.connected_state_desc = N'DISCONNECTED'
              OR drs.synchronization_health_desc = N'NOT_HEALTHY'
              OR drs.synchronization_state_desc = N'NOT SYNCHRONIZING'
              OR drs.is_suspended = 1 THEN 'CRITICAL'
			WHEN drs.synchronization_health_desc = N'PARTIALLY_HEALTHY'
			  OR drs.log_send_queue_size / 1024.0 >= @CriticalQueueMB
			  OR drs.redo_queue_size / 1024.0 >= @CriticalQueueMB THEN 'CRITICAL'
			WHEN drs.log_send_queue_size / 1024.0 >= @WarningQueueMB
			  OR drs.redo_queue_size / 1024.0 >= @WarningQueueMB THEN 'WARNING'
			WHEN drs.database_id IS NULL OR ars.role_desc IS NULL THEN 'INFO'
			ELSE 'OK' END AS status,
		ag.name AS availability_group, ar.replica_server_name, ars.role_desc, ars.connected_state_desc, ars.synchronization_health_desc AS replica_health, adc.database_name,
		drs.synchronization_state_desc, drs.synchronization_health_desc AS database_health, drs.database_state_desc, drs.is_suspended,
		CONVERT(decimal(18,2), drs.log_send_queue_size / 1024.0) AS log_send_queue_mb,
		CONVERT(decimal(18,2), drs.redo_queue_size / 1024.0) AS redo_queue_mb, drs.last_commit_time
FROM sys.availability_groups AS ag INNER JOIN sys.availability_replicas AS ar ON ar.group_id = ag.group_id
								   LEFT JOIN sys.dm_hadr_availability_replica_states AS ars ON ars.replica_id = ar.replica_id
								   LEFT JOIN sys.availability_databases_cluster AS adc ON adc.group_id = ag.group_id
								   LEFT JOIN sys.dm_hadr_database_replica_states AS drs  ON drs.group_id = ag.group_id AND drs.replica_id = ar.replica_id AND drs.group_database_id = adc.group_database_id
ORDER BY CASE WHEN ars.connected_state_desc = N'DISCONNECTED' OR drs.synchronization_health_desc = N'NOT_HEALTHY' OR drs.is_suspended = 1 THEN 1 ELSE 2 END,
    ag.name, adc.database_name, ar.replica_server_name;
