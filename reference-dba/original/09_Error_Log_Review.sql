/*
================================================================================================
SQL Server DBA Daily Checklist
Script: 09_Error_Log_Review.sql
Check: SQL Server Error Log Review

Purpose:
  Reads the current SQL Server error log and a configurable number of archives, then keeps rows from the requested time window. Optional search strings are passed directly to sp_readerrorlog.

How to run:
  Open in SSMS and execute as-is. Any configurable values are declared below with defaults.

Parameters:
  @HoursBack int = 24 -- Only error log entries occuring during the last 24 hours are returned
  @LogFilesToRead int = 2 -- Number of error log files to inspect, starting from the current one (@LogFilesToRead = 2 mean that it will read the current ERRORLOG and the previous ERRORLOG.1 files)
  @SearchText1 nvarchar(255) = NULL -- Optional first text filter passed to sp_readerrorlog (For example providing "Backup" kkeyword will filter to all messages that contains the word "Backup")
  @SearchText2 nvarchar(255) = NULL -- Optional second text filter passed to sp_readerrorlog. When supplied together with @SearchText1, sp_readerrorlog use both filter to narrow the results
  @OnlyCommonProblems bit = 1 -- setting the value equal to 0 will return all captured error-log row within the requested period

What it shows:
  -1- Log date, process information, archive number, and message text.
    - By default, common error/failure/corruption/I/O/memory patterns from the last 24 hours.

DBA notes:
  - sp_readerrorlog accepts archive number, log type, and two search strings. Date filtering is performed after the rows are captured.
  - Set @OnlyCommonProblems = 0 to return every captured row in the time window.
  - If an older archive cannot be read, the script skips it and prints the SQL Server error message. An error reading the current error log is rethrown.
  - The error keywords was added based on the author knowledge, you may add more keywords in the query filter at the end of the script

References / further reading:
  - How to Read Log File in SQL Server Using TSQL: https://www.mssqltips.com/sqlservertip/1476/how-to-read-log-file-in-sql-server-using-tsql/
  - sys.sp_readerrorlog (Microsoft Learn): https://learn.microsoft.com/en-us/sql/relational-databases/system-stored-procedures/sp-readerrorlog-transact-sql

Safety:
  Read-only. No configuration, schema, or data changes are made.
================================================================================================
*/
SET NOCOUNT ON;

DECLARE @HoursBack int = 24; -- Only error log entries occuring during the last 24 huors are returned
DECLARE @LogFilesToRead int = 2; -- Number of error log files to inspect, starting from the current one (@LogFilesToRead = 2 mean that it will read the current ERRORLOG and the previous ERRORLOG.1 files)
DECLARE @SearchText1 nvarchar(255) = NULL; -- Optional first text filter passed to sp_readerrorlog (For example providing "Backup" kkeyword will filter to all messages that contains the word "Backup")
DECLARE @SearchText2 nvarchar(255) = NULL; -- Optional second text filter passed to sp_readerrorlog. When supplied together with @SearchText1, sp_readerrorlog use both filter to narrow the results
DECLARE @OnlyCommonProblems bit = 1; -- setting the value equal to 0 will return all captured error-log row within the requested period

DECLARE @StartDate datetime = DATEADD(HOUR, -@HoursBack, GETDATE());
DECLARE @ArchiveNo int = 0;

DROP TABLE IF EXISTS #errorlog
DROP TABLE IF EXISTS #one_log

CREATE TABLE #errorlog(
    log_date datetime,
    process_info nvarchar(50),
    [text] nvarchar(max),
    archive_no int NULL
);

CREATE TABLE #one_log(
    log_date datetime,
    process_info nvarchar(50),
    [text] nvarchar(max)
);

WHILE @ArchiveNo < @LogFilesToRead
BEGIN
    BEGIN TRY
        TRUNCATE TABLE #one_log;

        INSERT INTO #one_log (log_date, process_info, [text])
        EXEC master.sys.sp_readerrorlog @ArchiveNo, 1, @SearchText1, @SearchText2;

        INSERT INTO #errorlog (log_date, process_info, [text], archive_no)
        SELECT log_date, process_info, [text], @ArchiveNo
        FROM #one_log;

    END TRY
	BEGIN CATCH
		IF @ArchiveNo = 0 THROW;

		PRINT 'Skipping error log archive '
			+ CONVERT(varchar(10), @ArchiveNo)
			+ ': '
			+ ERROR_MESSAGE();
	END CATCH;

    SET @ArchiveNo += 1;
END;

SELECT log_date,
       process_info,
       archive_no,
       [text]
FROM #errorlog
WHERE log_date >= @StartDate
  AND  (
      @OnlyCommonProblems = 0 -- if @OnlyCommonProblems is equal to 0 this will always return true and the record will appear within the results
      OR [text] LIKE '%Error:%'
      OR [text] LIKE '%Severity:%'
      OR [text] LIKE '%failed%'
      OR [text] LIKE '%corrupt%'
      OR [text] LIKE '%I/O requests taking longer%'
      OR [text] LIKE '%stack dump%'
      OR [text] LIKE '%insufficient memory%'
      OR [text] LIKE '%Error: 823%'
      OR [text] LIKE '%Error: 824%'
      OR [text] LIKE '%Error: 825%'  )
ORDER BY log_date DESC;

DROP TABLE IF EXISTS #one_log;
DROP TABLE IF EXISTS #errorlog;
