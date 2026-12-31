# Proposed collector registry

Each registry descriptor maps a stable collector ID and version to exactly reviewed projections by capability. It declares output schema/version, source grain, allowed databases/topology, typed parameter names/types/ranges, probe and permissions, data classification, cadence range, deadline, row/byte/window bounds and opt-in policy. Ship signed/reviewed application assets; `reference/` and `reference-dba/` are never loaded by the worker. Use immutable code/version binding, explicit readers and fail closed on unknown variants, mismatched shapes or policy. IDs below are design identifiers, not executable definitions.

| ID | Source family / policy | Contract | Owner |
|---|---|---|---|
| Target, Capture | reference 01–02; known catalog, identity and feature probes | Capability.v1 | T07, MON-02 |
| Instance, Database, Volume, File, LogSpace | server properties and scoped catalogs/DMVs; db-local log-space | Inventory.v1 / Storage.v1 | MON-03 |
| Requests, WaitEdges, Transactions | active user requests, waiting tasks, session and transaction state; no text | Activity.v1 | MON-04 |
| QSIntervals, QSRuntime, QSWaits | reference 03–05; bounded closed intervals; waits gated separately | Workload.v1 | T08 |
| Catalog, IndexUsage, PartitionSize, Hints, InstanceWaits, Variants | reference 06–12; approved object, capability and counter epochs where applicable | Catalog.v1 | T11 |
| Backup, AgentHistory, AgentActivity, TempdbSpace, ResourcePressure | bounded msdb/Agent, tempdb, memory and scheduler reads | Operations.v1 | MON-05 |
| Replica, RoleInventory, PhysicalIndex | separately opt-in; missing topology/visibility is not healthy | ExtendedOps.v1 | MON-06 |
| LocalPlan, LocalStatement | reference 13–14; explicit local-only feature extraction | QueryFeatures.v1 | T13 |
| ErrorCategory, Deadlock, Trace | fixed log categories, approved existing XE targets, sanitized trace input | Events.v1 | T18 |

Rules use contracts through validated reads; changing cadence or a health threshold cannot change SQL. New descriptors require fixture mapping, statement review, permission-denied/unsupported tests, lab reconciliation and an overhead check before enablement.
