# Preserve the fill and apply a separate compensating event

**Decision.** Consider rewriting the fill, replacing the position with a single snapshot, or replaying both events and assessing the resulting position. Choose the replay. Preserve both execution identities and keep normal order screening independent of simulated Operations clearance.

**Stop and resume.** A bust or unresolved conflicting input places exposure-increasing orders on hold. An external position reconciliation in the fixture must match the replayed position. The simulated Operations role then approves that specific reconciliation. Any intervening change or conflict invalidates the approval. The absolute cap stays 12 after the hold clears.

**Ownership.** The Tech Lead owns the journal and screening semantics. The simulated Operations reviewer owns the sign-off. A single local writer flushes each append. A torn line fails closed for operator review. The chosen behavior provides no guarantees for power loss or storage manipulation.
