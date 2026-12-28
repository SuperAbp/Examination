# 采用 Blazor Web App 单宿主集成模式作为 Admin 端目标架构

在将管理端从独立的 Angular SPA（`angular-admin`）迁移至 Blazor 的过程中，我们决定保留并锁定 `SuperAbp.Exam.Admin.Blazor` 的 `IsBlazorWebApp = true`（`InteractiveServer` + `InteractiveWebAssembly` 双模式）单宿主集成架构，由 Blazor 服务端宿主直接挂载 `ExamAdminApplicationModule`、`ExamEntityFrameworkCoreModule` 与 `ExamAdminHttpApiModule`，并通过 Cookie + OIDC 与 `AuthServer` 集成。这样做可以在保留 WASM 客户端交互体验的同时消除独立前端静态托管与跨域 JWT 运维复杂度，且一旦绑定依赖注入、Cookie 认证与路由渲染模式则较难回退。

## Considered Options

- **独立 Blazor WebAssembly 前端 + `SuperAbp.Exam.Admin.HttpApi.Host`**：延续 `angular-admin` 的前后端完全分离与 Bearer JWT 模式，但保留双进程部署、CORS 配置和 WASM 首屏下载开销，最终未采纳。
- **纯 Blazor InteractiveServer 单模式**：服务端完全掌控状态，无需维护 WASM 代理与双端模块（`ExamAdminBlazorClientModule`），但高并发或弱网下对 SignalR 长连接持续占用敏感，未作为唯一模式锁定。

## Consequences

- 同一份页面组件与依赖服务（如菜单、工具栏、状态服务）必须同时兼容 Server 渲染与 WebAssembly 渲染边界，不得假设运行环境恒为浏览器或恒为服务端。
- 管理端后续下线 `angular-admin` 时，需同步评估原专用于分离前端的 `SuperAbp.Exam.Admin.HttpApi.Host` 去留及其承载的事件总线队列（如 Rebus `exam-eventbus-admin`）。
