# 管理端 Rebus 事件总线队列归属与收口结论 (G-05 / Issue #89)

本文档用于收口 Spec #86 / Issue #89（对应迁移跟踪项 **G-05**）：完整盘点全仓 Rebus 分布式事件总线宿主、队列、发布者与订阅者，明确在 **Blazor 管理端单宿主 (`SuperAbp.Exam.Admin.Blazor`)** 替代 `SuperAbp.Exam.Admin.HttpApi.Host` 后的实际执行宿主与归属方案。

---

## 1. 全仓 Rebus 宿主与队列现状

全仓仅使用 **Rebus + PostgreSQL**（`Volo.Abp.EventBus.Rebus` `10.7.0` + `Rebus.PostgreSql` `9.1.1`），无 RabbitMQ / Kafka / Azure Service Bus 配置。

| 宿主项目 | 模块文件 | Rebus 队列名 (`InputQueueName`) | Transport / Subscription 表 | 单宿主拓扑下的定位 |
| :--- | :--- | :--- | :--- | :--- |
| `SuperAbp.Exam.Admin.Blazor` | `aspnet-core/src/SuperAbp.Exam.Admin.Blazor/ExamAdminBlazorModule.cs` | 默认 `"exam-eventbus-admin"`（支持 `EventBus:Rebus:InputQueueName` 覆盖） | 生产：`UsePostgreSql(conn, "Transports", inputQueueName)` / `StoreInPostgres(conn, "Subscriptions", isCentralized: true)`<br>测试：`EventBus:Rebus:UseInMemory = true` 时启用 `InMemNetwork` | **管理端目标单宿主**，承接原 `Admin.HttpApi.Host` 的分布式事件发布能力（无管理端订阅者） |
| `SuperAbp.Exam.Admin.HttpApi.Host` | `aspnet-core/src/SuperAbp.Exam.Admin.HttpApi.Host/ExamAdminHttpApiHostModule.cs` | `"exam-eventbus-admin"` | `UsePostgreSql(conn, "Transports", "exam-eventbus-admin")` / `StoreInPostgres(conn, "Subscriptions", isCentralized: true)` | **待下线旧管理端 API 宿主**；其事件总线发布职责已迁移至 `Admin.Blazor` |
| `SuperAbp.Exam.HttpApi.Host` | `aspnet-core/src/SuperAbp.Exam.HttpApi.Host/ExamHttpApiHostModule.cs` | `"exam-eventbus-web"` | `UsePostgreSql(conn, "Transports", "exam-eventbus-web")` / `StoreInPostgres(conn, "Subscriptions", isCentralized: true)` | **考生/Web 端宿主**，全仓唯一承载分布式事件订阅者与 SignalR 推送的宿主 |
| `SuperAbp.Exam.BackgroundServices` | `aspnet-core/src/SuperAbp.Exam.BackgroundServices/ExamBackgroundServicesModule.cs` | 未接入 Rebus（默认进程内 `LocalDistributedEventBus`） | 无 | 后台初始化 / 定时 Worker 宿主 |
| `SuperAbp.Exam.AuthServer` | `aspnet-core/src/SuperAbp.Exam.AuthServer/ExamAuthServerModule.cs` | 未接入 Rebus | 无 | 认证授权中心宿主 |

---

## 2. 全仓分布式事件发布者与订阅者盘点

| 分布式事件 (ETO) | 定义与自动发布配置 | 发布者 (Publisher) & 触发链路 | 订阅者 (Subscriber) & 所在宿主 | 单宿主拓扑下的实际执行宿主 |
| :--- | :--- | :--- | :--- | :--- |
| `EntityCreatedEto<NotificationEto>` | `Domain.Shared/Notifications/NotificationEto.cs`<br>自动实体事件配置：`Domain/ExamDomainModule.cs` (`AutoEventSelectors.Add<Notification>()`, `EtoMappings.Add<Notification, NotificationEto>()`) | 1. **管理端核心生产链路**：`ExaminationAdminAppService.CompleteAsync` → `ILocalEventBus.PublishAsync(ExamGradingCompletedEvent)` → `ExamGradingCompletedEventHandler` → `NotificationManager.NotifyAsync` → 持久化 `Notification` 自动发布 ETO。<br>2. `BackgroundServices/InitialDataWorker.cs`（仅演示数据初始化）。 | `NotificationSignalRHandler` (`HttpApi.Host/NotificationSignalRHandler.cs`)<br>实现 `IDistributedEventHandler<EntityCreatedEto<NotificationEto>>`，向 `NotificationHub` 推送 `"ReceiveNotification"`。 | **发布宿主**：`SuperAbp.Exam.Admin.Blazor`<br>**消费宿主**：`SuperAbp.Exam.HttpApi.Host` |
| `DataGenerationProgressUpdatedEto` | `Domain.Shared/DataGenerationProgressUpdatedEto.cs` | `UserExamManager.CreateQuestionsAsync` 通过 `IDistributedEventBus.PublishAsync` 发布（由后台任务 `UserExamCreateQuestionJob` 调用）。 | `DataGenerationProgressHandler` (`HttpApi.Host/DataGenerationProgressHandler.cs`)<br>实现 `IDistributedEventHandler<DataGenerationProgressUpdatedEto>`，向 `NotificationHub` 推送 `"ReceiveProgress"`。 | **发布宿主**：执行 `UserExamCreateQuestionJob` 的宿主（需接入同一 Rebus 拓扑）<br>**消费宿主**：`SuperAbp.Exam.HttpApi.Host` |
| `UserExamSubmittedEto` | `Domain.Shared/ExamManagement/UserExams/UserExamSubmittedEto.cs` | `UserExamManager.SubmitUserExamAsync` 通过 `IDistributedEventBus.PublishAsync` 发布（由后台任务 `SubmitUserExamJob` 调用；管理端 `ExaminationAdminAppService.TerminateAsync` 会入队该 Job）。 | `UserExamSubmittedHandler` (`HttpApi.Host/UserExamSubmittedHandler.cs`)<br>向 `NotificationHub` 推送 `"Submitted"`。（*注：详见第 4 节历史实现说明*） | **入队宿主**：`SuperAbp.Exam.Admin.Blazor`（`TerminateAsync`）<br>**执行/推送宿主**：`SuperAbp.Exam.HttpApi.Host` |

---

## 3. 全仓本地事件处理器 (`ILocalEventHandler`) 盘点

全仓共 **7 个** `ILocalEventHandler` 实现，均在当前进程内同步/异步执行，不依赖 Rebus 队列：

| # | 处理器 | 监听事件 | 所在程序集 | 单宿主拓扑下的执行宿主 |
| :--- | :--- | :--- | :--- | :--- |
| 1 | `ExamGradingCompletedEventHandler` | `ExamGradingCompletedEvent` | `SuperAbp.Exam.Domain` | `SuperAbp.Exam.Admin.Blazor`（由 `ExaminationAdminAppService.CompleteAsync` 触发，进而生成 `Notification` 并通过 Rebus 发布 `EntityCreatedEto<NotificationEto>`） |
| 2 | `Favorites/Events/QuestionDeletedEventHandler` | `QuestionDeletedEvent` | `SuperAbp.Exam.Domain` | 触发删题的宿主（`Admin.Blazor`） |
| 3 | `Mistakes/Events/AnsweredQuestionEventHandler` | `AnsweredQuestionEvent` | `SuperAbp.Exam.Domain` | 触发答题的宿主（`HttpApi.Host`） |
| 4 | `Mistakes/Events/QuestionDeletedEventHandler` | `QuestionDeletedEvent` | `SuperAbp.Exam.Domain` | 触发删题的宿主（`Admin.Blazor`） |
| 5 | `PaperManagement/Events/KnowledgePointDeletedEventHandler` | `KnowledgePointDeletedEvent` | `SuperAbp.Exam.Domain` | 触发删除知识点的宿主（`Admin.Blazor`） |
| 6 | `PaperManagement/Events/QuestionDeletedEventHandler` | `QuestionDeletedEvent` | `SuperAbp.Exam.Domain` | 触发删题的宿主（`Admin.Blazor`） |
| 7 | `UserExamSubmittedHandler` | `UserExamSubmittedEto` | `SuperAbp.Exam.HttpApi.Host` | `SuperAbp.Exam.HttpApi.Host` |

---

## 4. G-05 收口结论与配置说明

1. **订阅者归属结论**：
   - 原 `SuperAbp.Exam.Admin.HttpApi.Host`（队列 `exam-eventbus-admin`）**没有任何 `IDistributedEventHandler` 订阅者**；全仓所有分布式事件订阅者均在 `SuperAbp.Exam.HttpApi.Host`（队列 `exam-eventbus-web`）中。
   - 因此不存在需要迁移的管理端事件消费逻辑。

2. **发布者能力保留结论（为何不能直接丢弃管理端 Rebus）**：
   - 管理端是 `EntityCreatedEto<NotificationEto>` 的**唯一生产业务发布者**（管理员完成考试评分 `ExaminationAdminAppService.CompleteAsync` → 自动创建成绩发布通知并跨进程推送至考生端 SignalR）。
   - 为确保下线 `Admin.HttpApi.Host` 后跨进程通知链路无退化，已在 `SuperAbp.Exam.Admin.Blazor` 中接入 `AbpEventBusRebusModule`（`Volo.Abp.EventBus.Rebus` `10.7.0` + `Rebus.PostgreSql` `9.1.1`），默认沿用 `"exam-eventbus-admin"` 队列与 PostgreSQL `"Transports"` / `"Subscriptions"`（`isCentralized: true`）表，与 `HttpApi.Host` 共享同一套 Rebus 拓扑。

3. **测试与非 PostgreSQL 环境隔离配置**：
   - `EventBus:Rebus:InputQueueName`：可选，默认 `"exam-eventbus-admin"`。
   - `EventBus:Rebus:UseInMemory`：可选，默认 `false`；设为 `true` 时使用 Rebus `InMemNetwork`（无需 PostgreSQL）。`ExamAdminBlazorE2ETestHost` 已默认开启该选项，保障 SQLite In-Memory E2E 宿主零外部依赖启动。

4. **既有历史观察项（后续跟进）**：
   - `SuperAbp.Exam.HttpApi.Host/UserExamSubmittedHandler.cs` 当前实现的是 `ILocalEventHandler<UserExamSubmittedEto>`，而 `UserExamManager.SubmitUserExamAsync` 是通过 `IDistributedEventBus.PublishAsync` 发布。在多宿主部署且 `SubmitUserExamJob` 不在 `HttpApi.Host` 内执行时，会导致该 Handler 无法跨进程触发；建议在后续独立 Issue 中将其统一为 `IDistributedEventHandler<UserExamSubmittedEto>`。

---

## 5. 自动化验证覆盖

- **模块与配置单元测试**：`aspnet-core/test/SuperAbp.Exam.Application.Tests/Blazor/ExamAdminBlazorModuleEventBusTests.cs`
  - 验证 `ExamAdminBlazorModule` 依赖 `AbpEventBusRebusModule`。
  - 验证默认队列名为 `"exam-eventbus-admin"`。
  - 验证支持自定义 `EventBus:Rebus:InputQueueName` 及 `EventBus:Rebus:UseInMemory = true` 可无 PostgreSQL 正常启动 Rebus。
- **核心业务流集成测试**：`aspnet-core/test/SuperAbp.Exam.Application.Tests/Exams/ExaminationEventBusTests.cs`（由 `EfCoreExaminationEventBusTests` 在 SQLite EF Core 下执行）
  - 验证 `ExaminationAdminAppService.CompleteAsync` 触发 `ExamGradingCompletedEvent` → 生成 `Notification` → 通过 `IDistributedEventBus` 发布 `EntityCreatedEto<NotificationEto>`。
  - 验证 `ExaminationAdminAppService.TerminateAsync` 正常流转状态并入队 `SubmitUserExamArgs` 后台任务。
- **Blazor E2E 宿主回归**：`SuperAbp.Exam.Admin.Blazor.E2E.Tests` 在接入 `AbpEventBusRebusModule` 与 `EventBus:Rebus:UseInMemory = true` 后全部通过。
