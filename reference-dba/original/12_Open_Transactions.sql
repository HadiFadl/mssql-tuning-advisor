/*
================================================================================================
SQL Server DBA Daily Checklist
Script: 12_Open_Transactions.sql
Check: Old/Open Transactions

Purpose:
  Finds user transactions that have remained open longer than the configured threshold and shows the session plus the most recent client input.

How to run:
  Open in SSMS and execute as-is. Any configurable values are declared below with defaults.

Parameters:
  @MinutesOld int = 30 -- Minimum age of an active transaction before it is reported. By default, transactions that began less than a half hour will be ignored

What it shows:
  -1- Session/database/transaction IDs, transaction begin time and age, log bytes used, login/host/program, and input buffer text.
    - A ready-to-copy DBCC OPENTRAN command for the affected database as a follow-up check.

DBA notes:
  - The referenced MSSQLTips solution uses DBCC OPENTRAN to find the oldest transaction and DBCC INPUTBUFFER to see its command. This script uses the transaction DMVs to return all qualifying user transactions in one result set, then provides DBCC OPENTRAN as a follow-up command.
  - An open transaction can prevent log truncation and retain locks even when the session itself looks idle. In workloads that use row versioning, a long-running transaction can also delay version cleanup.

References / further reading:
  - Script to Find Oldest Open SQL Server Transaction: https://www.mssqltips.com/sqlservertip/4553/script-to-find-oldest-open-sql-server-transaction/

Safety:
  Read-only. No configuration, schema, or data changes are made.
================================================================================================
*/
SET NOCOUNT ON;

DECLARE @MinutesOld int = 30; -- Minimum age of an active transaction before it is reported.

SELECT trn.session_id, DB_NAME(dbtrn.database_id) AS database_name, active.transaction_id, active.name AS transaction_name, active.transaction_type,
	   active.transaction_state, active.transaction_begin_time, DATEDIFF(MINUTE, active.transaction_begin_time, GETDATE()) AS minutes_open,
       CONVERT(decimal(18,2), dbtrn.database_transaction_log_bytes_used / 1048576.0) AS log_mb_used,
       ss.login_name, ss.host_name, ss.program_name, ibuffer.event_info AS last_input,
       'DBCC OPENTRAN (' + CHAR(39) + DB_NAME(dbtrn.database_id) + CHAR(39) + ') WITH NO_INFOMSGS;' AS opentran_check
FROM sys.dm_tran_session_transactions AS trn INNER JOIN sys.dm_tran_active_transactions AS active  ON active.transaction_id = trn.transaction_id
											 LEFT JOIN sys.dm_tran_database_transactions AS dbtrn ON dbtrn.transaction_id = active.transaction_id
											 INNER JOIN sys.dm_exec_sessions AS ss  ON ss.session_id = trn.session_id
											 OUTER APPLY sys.dm_exec_input_buffer(trn.session_id, NULL) AS ibuffer
WHERE ss.is_user_process = 1  AND active.transaction_begin_time < DATEADD(MINUTE, -@MinutesOld, GETDATE())
ORDER BY active.transaction_begin_time, trn.session_id, dbtrn.database_id;
