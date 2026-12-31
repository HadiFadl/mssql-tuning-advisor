# MON-06 | Validate optional AG, role and physical-index sources

M7 · lab · Optional · Prerequisites T17, T11

## Implement

Add separately gated Replica, RoleInventory and PhysicalIndex entries, contracts and OPS-REPLICA/ROLE/PHYSICAL assessments in `src/Advisor.Collector/Optional`, `src/Advisor.Core/Monitoring`, `tests/Lab` and the support matrix. Restrict role data to approved pseudonymous metadata. Require bound object/partition and LIMITED scans only, no wildcard or secondary physical-statistics reads. No index maintenance or permission changes.

## Verify

Exercise AG primary/secondary visibility and failover only in a separately approved topology, hidden direct membership and unexpanded groups, null density and expensive scans with bounded cancellation. Document unsupported combinations and keep each module off until reconciled and budget-certified.
