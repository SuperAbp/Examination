# SuperAbp.Exam

在线考试系统（包含后端服务、考生端与管理端）的统一领域语言。

## Language

**题库（QuestionBank）**:
按业务域或专题归集**题目**的容器，用于组织题源范围，不等同于分类标签。
_Avoid_: 题集、分类库

**题目（Question）**:
独立的试题实体，包含题型（`SingleSelect`、`MultiSelect`、`Judge`、`FillInTheBlanks`）、题干、选项与答案，可挂接多个**知识点**。
_Avoid_: 试题（仅指题目实体时统一用“题目”；“试题”保留给试卷中的题目引用）

**知识点（KnowledgePoint）**:
挂接在**题目**上的树形/多维能力分类标签，用于按知识维度统计或配置**组卷规则**，不等同于**题库**。
_Avoid_: 题库分类、标签

**试卷（Paper）**:
用于一场或多场**考试**的试题结构蓝本，分为**固定试卷**与**随机试卷**两种类型。
_Avoid_: 考卷、模板

**固定试卷（Fixed Paper）**:
在组卷阶段即绑定明确**试题**集合与顺序的**试卷**。
_Avoid_: 静态试卷、模板卷

**随机试卷（Random Paper）**:
不预先绑定具体**题目**，而是通过**组卷规则**在开考生成**考生答卷**时按条件动态抽取**题目**的**试卷**。
_Avoid_: 规则卷、动态卷

**组卷规则（PaperQuestionRule）**:
隶属于**随机试卷**大题（Section）下的抽题策略，按**题库**、题型、**知识点**等条件定义抽题数量与分值。
_Avoid_: 抽题模板、随机策略

**考试（Examination）**:
面向一次正式测评的排期与规则配置主体，关联**试卷**并定义答题模式（`AnswerMode`）与审核模式（`ReviewMode`）及自身生命周期状态（`Draft`、`Published`、`Grading`、`Completed`、`Cancelled`、`Invalidated`）。
_Avoid_: 考试记录、场次

**考生答卷（UserExam）**:
单个考生参与一次**考试**时生成的作答实例与成绩载体，拥有独立状态机（`Waiting`、`InProgress`、`Submitted`、`Scored`、`Timeout`、`Invalidated`）。
_Avoid_: 考试记录、考卷

**统一审核（Unified Review）**:
**考试**的审核模式之一（`ReviewMode.Unified`），指整场**考试**结束后再统一批阅**考生答卷**并汇总出分。
_Avoid_: 集中审核、延迟判分

**实时审核（RealTime Review）**:
**考试**的审核模式之一（`ReviewMode.RealTime`），指考生交卷后立即触发自动或人工批阅流程。
_Avoid_: 即时判卷、自动审核

**人工阅卷（Manual Grading / Review）**:
管理端在**考生答卷**详情中由阅卷人对主观或待复核题目执行打分与评定的操作。
_Avoid_: 审核（单指人工作业评卷时统一使用“人工阅卷”）
