# ADR-0009: Treat `0.113.x` as a runtime family with separate data profiles

> Status: accepted on 2026-11-17

The project needs to bridge Mods built for the `0.111.0` baseline into the `0.113.x` test line without waiting for every role Mod to publish a new package. We will treat `0.113.x` as one runtime compatibility family for shared API, metadata, loader, Harmony-target, and runner rules, while keeping an independent data profile for each patch's cards, values, and content inputs. This keeps the adapter reusable without claiming that `0.113.0` and `0.113.1` have identical gameplay data.

The first bridge is one-way from `0.111.0` to the canonical `0.113.1` profile. Source identity must be proven from manifest, `compat-target`, or assembly evidence; an unknown source version fails closed. Rules are versioned by source-family to target-family, preserve original bytes, and may only produce `Ready` or `Repaired` when all declared conditions are satisfied. Unsupported IL layouts, native extensions, and unmodeled gameplay semantics remain explicit stops. A preflight result never satisfies a flow gate, content gate, or stability gate by itself.

This decision leaves the historical `0.111.0` evidence append-only, allows `0.113.0` and `0.113.1` to share a runtime adapter where evidence supports it, and requires patch-level data validation before a compatibility result can claim numerical correctness.
