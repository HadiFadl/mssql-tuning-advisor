# Owner-supplied DBA checklist reference

`original/` contains the 22 unmodified text files (21 SQL scripts plus README) extracted from `sql_server_dba_final.zip`. Archive SHA-256: `93a23de7bd073ce50a5f5e925f6f2f04c2cdff58699dcb7de5caa18300bc8ed0`. [SHA256SUMS](SHA256SUMS) pins extracted bytes; Git is configured to preserve line endings.

Static review covered every entry and checked for credential literals, private endpoints/paths and customer data. None were found in the supplied files. The scripts can return sensitive runtime data; do not record such output here. See the [script audit](../docs/monitoring/script-audit.md) and [traceability](../docs/monitoring/traceability.md). These files are historical inputs, never runtime resources, approved SQL, or live-tested collectors. The original engineering kit remains in `reference/`.
