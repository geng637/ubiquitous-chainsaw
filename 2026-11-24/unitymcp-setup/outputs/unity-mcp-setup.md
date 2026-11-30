# Unity MCP（unityMCP）接入状态说明

日期：2026-11-24

## 1. 当前安装状态（已验证）

- 桥接包：`Packages/com.coplaydev.unity-mcp`（9.6.8，嵌入包），已在 `Packages/manifest.json` 注册，`packages-lock.json` 已记录
- 编译：`MCPForUnity.Editor.dll` / `MCPForUnity.Runtime.dll` 均生成成功，`Editor.log` 无 `error CS`
- 桥接：`StdioBridgeHost` 监听 `127.0.0.1:6400`（由 Unity 主进程持有）
  - 握手：`WELCOME UNITY-MCP 1 FRAMING=1`
  - 状态文件：`C:\Users\50940\.unity-mcp\unity-mcp-status-<hash>.json`，约每 3 秒刷新心跳
- 项目：`轮回牌局`；Unity：`2022.3.62f3c1`
- 已实测成功的调用：`manage_scene get_active` → `SampleScene`（`Assets/Scenes/SampleScene.unity`，buildIndex 0，4 个根节点，`isDirty=true`）

Unity 菜单 `Window > MCP For Unity` 里显示的 Socket Port 可能仍是旧值 6401，而实际监听为 6400；以实际监听与状态文件为准（用户自行在窗口修改即可）。

## 2. 为什么在 Trae 里用不了（已定位）

- Trae 启动的 MCP server 进程能正常启动、能读取 `UNITY_MCP_STATUS_DIR` 等环境变量，但**从不向 127.0.0.1:6400 发起任何 TCP 连接**：
  - 用本地模拟桥接（6499）测试，模拟端一次连接都没收到；
  - Unity 侧 `Client connected` 计数在工具调用前后不变（40→40），而手工探测后变为 41；
- 同一份 9.6.8 代码在普通进程（非 Trae 启动）里可以正常发现实例并驱动 Unity；
- 已检查 Trae 配置（`%APPDATA%\Trae CN\User\settings.json`、`mcp.json`、`.trae-cn/permission/global.json`、`.trae-cn/mcps/*/SERVER_METADATA.json`），**没有**可安全放开的 MCP 网络/沙箱开关；`network.default` 本身已是 allow。
- 结论：属 Trae 宿主对 MCP server 进程的本地网络隔离，配置层面无法绕过。试过的状态目录迁移（项目内 `.mcp-status`、`%LOCALAPPDATA%\UnityMCP\status`）均无效，已清理。

## 3. 可用用法（stdio，已验证）

在任意支持 stdio MCP 的客户端（Claude Desktop、Cursor 等）中新增服务器：

```json
{
  "mcpServers": {
    "unityMCP": {
      "command": "C:\\Users\\50940\\Downloads\\unity-mcp-9.6.8\\unity-mcp-9.6.8\\Server\\.venv\\Scripts\\python.exe",
      "args": ["-m", "main"]
    }
  }
}
```

- 不需要任何 env：默认读取 `C:\Users\50940\.unity-mcp` 下的状态文件；
- 前置条件：Unity 已打开且桥接在 6400 监听（本仓库内已满足）；
- 验证：调用 `manage_scene` 的 `get_active`，应返回 `SampleScene`。

## 4. 日后排查要点

1. 先看端口：`Get-NetTCPConnection -State Listen -LocalPort 6400` 应存在且持有者是 Unity 进程；
2. 看状态文件心跳：`C:\Users\50940\.unity-mcp\unity-mcp-status-*.json` 的 `last_heartbeat` 应在 3 秒内刷新；
3. 手工握手：向 6400 连接应收到 `WELCOME UNITY-MCP 1 FRAMING=1`；
4. 若服务端报 `No Unity Editor instances found`：
   - 用普通进程启动 server（上面的 stdio 配置）能通 → 说明是客户端宿主限制（如 Trae 的 MCP 网络隔离）；
   - 普通进程也不通 → 检查状态文件目录（`Path.home()/.unity-mcp`）、端口与包是否编译完成；
5. 不要用 `UNITY_MCP_STATUS_DIR` 指向工作区做长期方案：已实测对 Trae 宿主无效；
6. 日志位置：`%LOCALAPPDATA%\UnityMCP\Logs\unity_mcp_server.log`（服务端）、`%LOCALAPPDATA%\Unity\Editor\Editor.log`（Unity）。
