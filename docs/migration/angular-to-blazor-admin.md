# Admin 端 Angular → Blazor 迁移分析与差异台账（基于 C# Anything 方法论）

本文档对照《C# Anything：用 C# 改写一切》的 **Record（记录）→ Port（移植）→ Diff/Gate（验证门禁）→ Lift（整体替换）** 四步方法论，沉淀本次将管理端从 `angular-admin` 迁移至 `SuperAbp.Exam.Admin.Blazor` 的边界决策、差异台账与准出标准。

- 领域术语表：[GLOSSARY.md](../../GLOSSARY.md)
- 宿主架构决策：[0001-blazor-webapp-single-host.md](../adr/0001-blazor-webapp-single-host.md)

---

## 1. 四阶段对齐总览

| 阶段 | 当前状态 | 已确立策略 |
| :--- | :--- | :--- |
| **Record（记录）** | 尚无 `angular-admin` 自动录制语料 | 跳过重度 HTTP/HAR 全量录制；以后端应用服务 `[Authorize]` 与领域状态机为契约基线，通过 Playwright 脚本化核心业务流建立回归基线。 |
| **Port（移植）** | 业务页面主体已迁至 MudBlazor 9.7.0（`IsBlazorWebApp = true`） | 保留 Blazor Web App（`InteractiveAuto`）单宿主集成模式（见 ADR-0001）；核心业务域保持行为等价，边缘模块允许有限取舍并登记台账。 |
| **Diff / Gate（验证门禁）** | 仅存在 `ExamAdminBlazorModuleAuthenticationTests.cs` | 建立“核心业务流 Playwright E2E（SQLite In-Memory + 测试认证 Handler）+ 显式差异台账”作为合并/上线前门禁。 |
| **Lift（整体替换）** | `angular-admin` 与 `Admin.HttpApi.Host` 仍在仓库中 | 采用短期双端并行过渡；待差异台账非刻意项清零、自动化门禁全绿及真实库联调走查完成后，下线 `angular-admin` 并评估归档 `Admin.HttpApi.Host`。 |

---

## 2. 差异台账（Diff Ledger）

### 2.1 刻意差异（已确认保留/取舍）

| 编号 | 模块/维度 | Angular 原实现 | Blazor 现实现 | 决策说明 |
| :--- | :--- | :--- | :--- | :--- |
| **D-01** | 宿主与认证模式 | 独立 SPA，通过 JWT Bearer 调用 `SuperAbp.Exam.Admin.HttpApi.Host` | `Blazor Web App`（`InteractiveAuto`）单宿主，Cookie + OIDC 对接 `AuthServer` | 见 [ADR-0001](../adr/0001-blazor-webapp-single-host.md)。 |
| **D-02** | 菜单管理 | `routes.ts` 挂载 `@super-abp/ng.menu-management` | 不迁移 | 管理端菜单收敛到代码声明式 `ExamMenuContributor`。 |
| **D-03** | 锁屏页 | `routes.ts` 包含 `/passport/lock` | 不迁移 | 依赖 Cookie + OIDC 会话管理，不再维护前端本地锁屏。 |
| **D-04** | 个人账号设置 | 站内 `/account/settings`（基本信息、修改密码） | 外链跳转 `AuthServer` 的 `/Account/Manage` | 账号资料与凭据修改统一收口至认证中心。 |
| **D-05** | 站内通知刷新 | `/sys/notifications` 列表页 | 新增顶部 `NotificationBell.razor` + `NotificationStateService.cs` | 保持首屏加载与组件内事件刷新，暂不引入 SignalR 实时推送。 |

### 2.2 非刻意差异 / 阻塞项（Lift 前必须清零）

| 编号 | 涉及文件 | 差异现象 | 要求处理方式 |
| :--- | :--- | :--- | :--- |
| **G-01** | `ExamMenuContributor.cs` | `ConfigureUserMenuAsync` 仅在 `OperatingSystem.IsBrowser()` 分支添加 `Account.Manage`，Server 渲染 `else` 分支为空 | 补齐 Server 渲染分支的 `Account.Manage` 菜单项，确保双渲染模式一致。 |
| **G-02** | `UserExamAdminAppService.cs` | 应用服务类级未声明 `[Authorize]`，而 Blazor 路由要求 `ExamPermissions.Exams.Default`（Angular 原路由也未挂守卫） | 以后端契约为单一事实源，为 `UserExamAdminAppService` 补齐 `[Authorize(ExamPermissions.Exams.Default)]`。 |
| **G-03** | `Notifications.razor` | 页面声明 `@attribute [Authorize(Policy = ExamPermissions.Notifications.Default)]`，但后端 `NotificationAdminAppService.GetMyListAsync` 仅要求 `[Authorize]`（Angular 路由亦无策略守卫） | 将页面授权对齐为普通 `[Authorize]`（或确认所有管理角色默认拥有 `Exam.Notifications.Default`），避免普通已登录管理员误遇 403。 |
| **G-04** | `QuestionEdit.razor`、`QuestionImport.razor`、`PaperEdit.razor` | 页面路由级仅检查 `Default` 权限，而 Angular 路由分别细粒度校验 `Questions.Create/Update/Import` 与 `Papers.Create/Update` | 在页面入口或路由层补齐对应细粒度权限校验，与后端方法级 `[Authorize]` 保持一致。 |
| **G-05** | `ExamAdminHttpApiHostModule.cs` / `ExamAdminBlazorModule.cs` | Rebus 队列 `exam-eventbus-admin` 仅挂载在 `Admin.HttpApi.Host`，`ExamAdminBlazorModule` 未引入 `AbpEventBusRebusModule` | 下线 `Admin.HttpApi.Host` 前核实该队列是否存在必需订阅者，必要时迁入 `Admin.Blazor` 或统一收口到 `BackgroundServices`。 |

---

## 3. Diff / Gate 测试门禁设计

1. **认证配置单测（已有）**  
   保留 `ExamAdminBlazorModuleAuthenticationTests.cs` 验证 Cookie + OIDC 方案与参数绑定。
2. **Playwright 核心闭环 E2E（待建）**  
   - **运行载体**：`aspnet-core/test/` 下单进程测试宿主（`WebApplicationFactory` / TestHost）+ **SQLite In-Memory**（`Data Source=:memory:`，复用现有测试与种子数据经验）+ 测试认证 Handler 注入管理员 Claims。
   - **首期覆盖范围（三条高风险业务闭环）**：
     1. **题库与题目流**：`SingleSelect`、`MultiSelect`、`Judge`、`FillInTheBlanks` 四种题型的选项交互、填空题 `FixedOrder` / `RequiredAnswerCount` 约束，以及 `QuestionImport` 文本导入校验与错误提示。
     2. **组卷流**：**固定试卷（Fixed Paper）** 手动选题与分值重算；**随机试卷（Random Paper）** 大题维护与**组卷规则（PaperQuestionRule）** 抽题条件/数量校验。
     3. **考试与人工阅卷流**：`ExaminationStatus`（`Draft` → `Published` → `Grading` → `Completed`/`Cancelled`/`Invalidated`）动作显隐与流转；`ReviewMode.Unified` 与 `ReviewMode.RealTime` 下 `UserExamView` 的**人工阅卷**入口条件与打分提交。

---

## 4. Lift（整体替换）准出清单

在满足以下全部 3 项条件后，可执行移除 `angular-admin` 并归档/下线 `SuperAbp.Exam.Admin.HttpApi.Host`：

- [ ] 差异台账第 `2.2` 节中的所有阻塞项（`G-01` ~ `G-05`）已修复并验证；
- [ ] `dotnet test` 全量通过，且三条核心业务闭环的 Playwright E2E 回归全部通过；
- [ ] 在真实 PostgreSQL + `AuthServer` 联调环境下完成一轮完整考务人工走查（建题/导题 → 固定/随机组卷 → 发布考试 → 考生答卷 → 人工阅卷与出分）。
