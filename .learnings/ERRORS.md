# Errors

Command failures and integration errors.

---

## [ERR-20261205-001] unity_mcp_stdio_probe

**Logged**: 2026-12-05T10:35:00+08:00
**Priority**: medium
**Status**: pending
**Area**: config

### Summary
A manual Python subprocess probe of the Unity MCP stdio server hung and was terminated without producing output.

### Error
```
Exit code: 1
Signal: SIGTERM
```

### Context
- Attempted to launch `uvx --from mcpforunityserver==9.6.8 mcp-for-unity --transport stdio`, send MCP `initialize`, then `tools/list`.
- Direct `mcp-for-unity --help` succeeded and installed the package dependencies.
- Updated `C:\Users\赵胤昌\.workbuddy\mcp.json` to enable the existing `unityMCP` entry; JSON validation passed.

### Suggested Fix
Verify the live connection after restarting WorkBuddy so its managed MCP client handles stdio framing and process lifecycle. Avoid ad-hoc subprocess probes unless stdout/stderr are read concurrently with unbuffered output.

### Metadata
- Reproducible: unknown
- Related Files: C:\Users\赵胤昌\.workbuddy\mcp.json

---
