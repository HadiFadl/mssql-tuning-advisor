/*
================================================================================================
SQL Server DBA Daily Checklist
Script: 17_Sysadmin_Logins.sql
Check: Sysadmin Role Membership

Purpose:
  Lists direct members of the sysadmin fixed server role with basic login metadata.

How to run:
  Open in SSMS and execute as-is. Any configurable values are declared below with defaults.

Parameters:
  None. Run the script as-is.

What it shows:
  -1- Login name/type, disabled state, default database, create date, and modify date.

DBA notes:
  - Windows group membership is not expanded. A Windows group shown here may grant sysadmin rights to multiple Active Directory users.
  - The output shows direct role membership recorded in SQL Server.

References / further reading:
  - Tables and Views for Auditing SQL Server Logins: https://www.mssqltips.com/sqlservertip/2026/tables-and-views-for-auditing-sql-server-logins/

Safety:
  Read-only. No configuration, schema, or data changes are made.
================================================================================================
*/
SET NOCOUNT ON;

SELECT member.name AS login_name, member.type_desc, CASE member.is_disabled WHEN 1 THEN 'YES' ELSE 'NO' END AS disabled,
       member.default_database_name, member.create_date, member.modify_date
FROM sys.server_principals AS member INNER JOIN sys.server_role_members AS rm ON rm.member_principal_id = member.principal_id
									 INNER JOIN sys.server_principals AS rolep ON rolep.principal_id = rm.role_principal_id
WHERE rolep.name = N'sysadmin'
ORDER BY member.is_disabled, member.name;
