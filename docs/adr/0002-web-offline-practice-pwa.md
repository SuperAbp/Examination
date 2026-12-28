# 采用 PWA + IndexedDB + 后端离线打包与 LWW 同步架构实现用户端离线刷题

为满足用户在后端服务及前端站点整机停服时仍可在 `angular-web` 中正常使用**题库**刷题、我的收藏与我的错题功能，同时严格禁止离线参与**考试**（`Examination` / `UserExam`）及其他在线专属功能，我们决定采用 **PWA（`@angular/service-worker`）+ IndexedDB（Dexie.js）+ 离线同步队列** 的前后端协同架构：

- **应用外壳与启动降级**：依托生产环境 HTTPS（或本机 `localhost`）启用 Angular Service Worker 预缓存 `angular-web` 应用外壳与 `/getEnvConfig` 环境配置；本地缓存最近一次 `/api/abp/application-configuration` 与 `/api/abp/application-localization` 快照，使后端不可达时 ABP 应用仍可正常引导；通过 `ServerConnectivityService`（浏览器网络事件 + `GET /health` 探活 + HTTP 异常拦截）识别“服务未启动”。
- **离线身份与功能隔离**：要求用户至少在线登录过一次，离线时以最近登录的 `(tenantId, userId)` 快照放行刷题路由（不设离线有效期，OAuth Token 过期不阻断离线刷题，联网回传前若失效再引导重新登录）；在线主动退出登录时彻底清空本地 IndexedDB 缓存与用户快照。**考试**、我的考试、公告与通知等路由挂接 `onlineOnlyGuard`，Service Worker 显式禁止缓存考试接口，离线打开首页 `/` 自动跳转到 `/question-banks`，导航栏中在线专属菜单置灰禁用。
- **离线数据与版本控制**：给 `QuestionBank` 新增持久化递增版本号 `ContentVersion`（通过 ABP 实体变更事件自动递增，并覆盖管理端批量导入与移库写路径），给 `Training` 新增 `LastModificationTime`；后端提供**题库**离线打包接口、用户收藏/错题打包接口以及幂等批量同步接口。前端仅在**题库**列表/详情页与收藏/错题页提供下载、更新与同步入口（不设独立离线管理面板），在线进入已缓存**题库**时静默比对 `ContentVersion` 并后台更新。
- **离线写操作与冲突合并**：离线作答与收藏增删即时写入本地 IndexedDB（同步更新本地答题卡、错题次数与收藏状态）并入队去重 `syncQueue`；检测到后端恢复在线后自动批量回传，服务端按 `clientUpdatedAt` 与 `Training.LastModificationTime ?? CreationTime` 执行 LWW（最后操作时间覆盖）合并，并同步累加服务端错题计数，跳过已删除**题目**并通知前端清理。

## Considered Options

- **桌面/移动端套壳客户端（Tauri / Electron / Capacitor 封装 `angular-web`）**：可规避浏览器清缓存与 HTTPS 限制，但引入客户端打包、分发与升级运维成本，当前优先沿用 Web 形态，后续如需独立客户端可在同一套本地仓储抽象上平滑套壳。
- **纯前端离线化（零后端改动，逐题拉取 + 逐条回放同步）**：无需后端迁移与新接口，但下载单个**题库**存在严重 N+1 请求，联网回放易触发并发冲突，且缺少精确版本校验与 LWW 时间戳支撑，未采纳。
- **实时聚合计算题库版本号（无 `ContentVersion` 字段）**：无需维护写路径版本递增，但**题库**列表页无法零额外开销直接标记“有更新”，且 `QuestionKnowledgePoint` 缺少审计字段，最终选择持久化 `ContentVersion`。

## Consequences

- `QuestionBank` 与 `Training` 需新增一次 EF Core 数据库迁移（分别为 `ContentVersion` 与 `LastModificationTime`），且管理端所有修改**题库**、**题目**、选项与**知识点**关联的写路径（含批量导入/移库）必须保证递增对应**题库**的 `ContentVersion`。
- 生产环境 `angular-web` 必须保持通过 HTTPS（或本机 `localhost`）访问，且用户需在有网时至少访问并缓存过**题库**，整机停服后方可离线刷题；若浏览器主动清除站点数据，本地未同步记录与已下载**题库**也会一并丢失。
- **题目**答案与解析会在下载离线包时下发并存储在浏览器 IndexedDB 中（与在线刷题可随时查看解析的安全边界一致），而**试卷**（`Paper`）与**考生答卷**（`UserExam`）绝不落盘缓存，确保正式**考试**的防泄密与在线强约束不受影响。
