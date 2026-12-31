# MON-03 | Collect instance, database and storage evidence

M2 · offline · Prerequisite MON-02

## Implement

Add fixed `Instance`, `Database`, `Volume`, `File` and db-local `LogSpace` projections under `src/Advisor.Collector/Inventory` and `Storage` with typed Core mappings. Capture startup, database state/role/recovery/reuse, volume bytes, file allocation/limits/growth and log utilization, scoped to approved databases. Publish facts and source states; thresholds and long-term history are later work. Omit physical paths; never use dynamic DBCC or sweep unauthorized catalogs.

## Verify

In collector tests cover shared volumes, unknown IDs, cap sentinels, zero/unknown size, offline/protected DB, visibility restrictions, volume permission denied and correct byte/page conversion. T09 reconciles SQL and confirms overhead/cancellation in the lab.
