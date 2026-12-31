# DBA script traceability

Original filenames are pinned in [SHA256SUMS](../../reference-dba/SHA256SUMS); IDs below are the two-digit filename prefix. Proposed collectors and contracts are in the [registry](collector-registry.md). Primary tasks own implementation; listed downstream tasks own screens, rules or correlation. The summary has no second collection path.

| Original | Adapted collector or reused source | Contract | Rule/use | Workspace module | Tasks |
|---|---|---|---|---|---|
| 00 | Compose detailed sources 01–12 as applicable | Inventory/Storage/Operations/Activity.v1 | Checklist rollup | Overview, Daily Checks | MON-10A, MON-12 |
| 01 | Target (reference 01), Instance (reference 11 boot marker) | Inventory.v1 | OPS-RESTART | Overview | T07, MON-03, MON-08 |
| 02 | Target (reference 01), Database | Inventory.v1 | OPS-DB | Overview, Health | MON-03, MON-08 |
| 03 | Backup | Operations.v1 | OPS-BACKUP | Health, Daily Checks | MON-05, MON-08, MON-12 |
| 04 | AgentHistory | Operations.v1 | OPS-AGENT | Health, Incidents | MON-05, MON-08, MON-13 |
| 05 | AgentActivity, AgentHistory | Operations.v1 | OPS-AGENT | Health | MON-05, MON-08 |
| 06 | Volume | Storage.v1 | OPS-SPACE, capacity forecast | Overview, Capacity | MON-03, MON-08, MON-09 |
| 07 | LogSpace, Database | Storage.v1 | OPS-LOG | Overview, Incidents | MON-03, MON-08, MON-11 |
| 08 | File | Storage.v1 | OPS-GROWTH | Overview, Capacity | MON-03, MON-08, MON-09 |
| 09 | ErrorCategory | Events.v1 | OPS-EVENT (context) | Incidents | T18, MON-13 |
| 10 | WaitEdges, Requests, Transactions | Activity.v1 | LOCK-01 consumes graph | Live Activity, Investigations | MON-04, MON-10A, T14, MON-11 |
| 11 | Requests | Activity.v1 | OPS-REQUEST | Live Activity | MON-04, MON-08 |
| 12 | Transactions, Requests, LogSpace | Activity/Storage.v1 | OPS-TRAN, LOCK-01 | Live Activity, Investigations | MON-04, MON-08, T14, MON-11 |
| 13 | Deadlock | Events.v1 | OPS-EVENT, LOCK-01 context | Incidents | T18, MON-13 |
| 14 | TempdbSpace | Operations.v1 | OPS-TEMPDB | Health, Capacity | MON-05, MON-08, MON-09 |
| 15 | ResourcePressure, InstanceWaits (reference 11) | Operations/Catalog.v1 | OPS-PRESSURE; MEM-01 and IO-01 use separate corroboration | Health, Investigations | MON-05, MON-08, MON-11, T19 |
| 16 | Replica | ExtendedOps.v1 | OPS-REPLICA | Health | MON-06 |
| 17 | RoleInventory | ExtendedOps.v1 | OPS-ROLE | Health, Daily Checks | MON-06, MON-12 |
| 18 | Capture, QSIntervals/QSRuntime/QSWaits (reference 02–05), Core workload/regression | Capability/Workload.v1 | REG-01 | Performance, Investigations | T08, MON-10A, T14, MON-11 |
| 19 | Catalog and PartitionSize (reference 06/08) | Catalog.v1 | Size context for IDX-01/02 | Performance, Indexes | T11, T15, T16 |
| 20 | PhysicalIndex with Catalog/PartitionSize eligibility | ExtendedOps/Catalog.v1 | OPS-PHYSICAL (review clue only) | Health, Indexes | MON-06, T15 |
| README | Provenance only | — | — | — | M1-P |
