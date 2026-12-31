SQL Server DBA Daily Checklist
=================================================================

This folder contains 21 standalone T-SQL scripts. Each script can be opened in SSMS and run as-is; configurable values are declared at the top of the SQL body with defaults.

The opening comment in each file explains:
- purpose
- parameters and defaults
- result set
- DBA notes/caveats
- human-authored references / further reading

Always start with 00_Daily_Check_Summary.sql as an entry point, then go through a specific script if required.

Compatibility
-------------
Target: SQL Server 2016 and later Database Engine. Some DMVs require VIEW SERVER STATE / VIEW DATABASE STATE (or the newer SQL Server 2022 permission equivalents). Availability Group and Query Store scripts require those features to be available/enabled.

Safety
------
The scripts are diagnostic/read-only. They do not rebuild indexes, kill sessions, shrink files, change database options, or modify application data.
