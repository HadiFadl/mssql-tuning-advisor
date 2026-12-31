# Telemetry contracts

Each manifest carries schema/collector version, run/attempt ID, explicit demo/live provenance, target and optional database/epoch, source lifetime, capability version, UTC observation start/end and source bounds, requested vs covered population, collection status/reason, limits, rows/bytes and duration. Keep source-local wall times with precision/offset confidence; normalize only when offset is known. Never treat restart identity timestamps or ambiguous Agent/backup times as inherently UTC. Rows use typed IDs, enums, nullable metrics and explicit units; reject unknown versions, nonfinite numbers and impossible values except documented sentinel/null representations.

| Contract | Grain and fields |
|---|---|
| Capability.v1 | Target/database, collector and observed policy version: build, edition, role, compatibility, permissions/visibility, setting flags and evidence reason; independent source probes. |
| Inventory.v1 | Target+instance lifetime sample (build, boot marker, elapsed ms); database+epoch sample (state, access mode, recovery, role, read-only, auto-close, reuse wait). Confirm database incarnation on restore/recreate, and separate Query Store generation on clear; quarantine ambiguous transitions. |
| Storage.v1 | Per-volume and file sample with stable scoped keys, allocated/free/total bytes, file type, fixed growth bytes or growth percent, size mode/limit, per-database log total/used bytes and reuse wait. Percentages validated on consistent nonzero denominators. No mount paths. |
| Activity.v1 | Sample+session lifetime+request ID; elapsed/CPU/wait ms, request I/O counts (logical pages separate), status and command class. Wait-edge task keys and special blocker codes; transaction ID+database epoch owns log bytes, separate session-link rows. Preserve sample skew, truncation and ambiguity. |
| Workload.v1 | Database and Query Store generation + plan + closed interval + execution type; query/context, variants, calls, duration/CPU ms and 8 KiB read pages. Wait category keyed separately in ms. Use raw microsecond means only in raw fixture conversion, never multiply pre-aggregated facts again. |
| Catalog.v1 | Definition versions, ordered keys/includes and visibility by bound object and index; partition page counts and bytes; usage, hints and instance wait counters with lifetime/reset detection; separate variants linkage. |
| Operations.v1 | Backup database identity/type/finish and history scope; Agent job run ID+history level and runtime ms; tempdb per file/allocation class and separate session/request page counts; memory bytes and scheduler counts, no raw messages. |
| ExtendedOps.v1 | AG/replica/group DB/role sample (queue bytes, sync states, scope); approved direct role membership tokens/flags; physical index/partition/scan mode (page counts, density/fragmentation percentages, optional record count). |
| QueryFeatures.v1 | Locally parsed allowlisted features by bound query/plan and definition version, tagged observed/compiled/estimated with no original text/XML. |
| Events.v1 | Source instance/epoch, stable buffer/offset and occurrence identity, event time, safe category and allowlisted scope, source bounds/loss and sampling metadata. Preserve genuine repeats, never advance a cursor across an uncommitted buffer. |

Collection outcome and freshness are separate axes:

| State | Meaning and presentation |
|---|---|
| Missing | No trustworthy observation for the requested scope/window, including not-yet-run; show unknown and reason (disabled, timeout with no batch, history gap, etc.). |
| Stale | Previously collected facts exceed source-specific freshness or expected interval; display as last known with age and latest attempt status. |
| Partial | Some scoped data is valid but a subset is missing, capped, inaccessible, skewed or inconsistent. Show covered part; suppress population conclusions and completeness-dependent rules. |
| Permission denied | Required access explicitly denied; distinguish metadata ambiguity (`partial`/`missing`) from explicit denial. Preserve any independently successful source. |
| Unsupported | Confirmed engine, feature, role or topology cannot provide this source; distinguish a supported but disabled feature in reason codes. |
| Collected | Complete for the declared scope and coverage, including an authoritative empty result; zero permitted only when measured or derived from confirmed complete coverage. |

Historical snapshots are append-only under an idempotent sample ID; authoritative Query Store refresh replaces runtime rows and independently covered waits transactionally, including deletions, without converting a failed wait attempt to an empty population. A prior wait batch can be last-known with its age, not fresh for a failed read. Rollups carry completeness and denominators. Counter rates require monotonic pairs in the same lifetime; resets, long gaps and id reuse break continuity.
