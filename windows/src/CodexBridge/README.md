# MIU 3.2.7 · Codex 任务桥接

Engine 持有一个 `Miu.CodexBridge326`，在应用退出时 Dispose。WPF dispatcher 上调用 `Bridge326.Open(bridge, owner: Desk, initialPrompt: text, creative: false)`；智能创作入口传 `creative: true`。窗口预填草稿，用户点击开始才向官方 Codex 提交。建议复用已打开的窗口。关闭窗口解除订阅，并拒绝待决审批；不结束后台任务。

创作区可调用 `Bridge326.Open(bridge, owner, initialPrompt, creative, IReadOnlyList<string> selectedAttachmentPaths)`，或直接构造 `new Bridge326(bridge, initialPrompt, creativeMode, selectedAttachmentPaths)`。原签名保留。只传用户明确选中的原始文件绝对路径，按原顺序传入；不要传缩略图、缓存或整个会话素材库。打开窗只预填；可以移除，再核对原路径、数量和顺序。点击开始、Ctrl+Enter 或手动 CLI 均需在确认窗明确继续，默认返回。本机 Skills 发现和选择参考图不复制草稿素材。首次提交中单独选择的图片（不展开文件夹）以快照路径作为 localImage；其他素材按索引位置可在工作区读取。修改后的逐项审核结果决定顺序。

| Hook | 行为 |
|---|---|
| `PrepareAsync(title, selected)` | 复制选定素材，创建空的独立成果目录，返回本地任务 key。将相同文件名或重复选择分别保存在 inputs/001、002 等编号位置；持久索引只存相对路径。 |
| `StartTurnAsync(key, text, creative, skill, snapshotImage)` | 新线程 thread/start，已有线程 thread/resume；核对实际权限、根目录和 MCP 清单后 turn/start。返回官方 turn ID，不等于完成。 |
| `ResumeAsync(key)` / `RefreshAsync(key)` | 前者准备继续；后者 thread/read 获取既有轮次，不执行指令。尚未提交的线程可能没有持久历史。 |
| `Query(search)` / `QueryAsync(search)` | 本地快照 / 按桥接任务 cwd 分页 thread/list，仅接受已登记线程。按标题或线程 ID 过滤。 |
| `Changed(key)` / `Read(key)` | 回调可能在后台线程；UI 应调度并合并刷新。空 key 表示连接或目录变化。快照包含当前轮次、状态和条目。 |
| `Approvals(key)` / `Decide(key, requestId, accept)` | ID 为不透明字符串。仅同一活动轮次、同一 item、完整可审查且目标全在 results 的文件变更可允许一次；变更替换、窗口关闭或超时拒绝。 |
| `InterruptAsync(key)` | 针对当前 threadId + turnId 发 turn/interrupt；等待服务端完成事件，不提前报成功。 |
| `SkillsAsync(key)` / `SelectSkillLibraryAsync(dir)` | 使用 skills/list 返回的启用条目，按真实名称和路径显式选择。可选专用 skills 目录，交给 skills/extraRoots/set。 |
| `ResultFiles(key)` | 扫描实际存在的本地成果；文件清单归任务，条目 Files 依官方结构化事件归轮次和 item。 |
| `OpenLogin()` / `OpenCli(key)` | 打开官方交互登录或新手动 CLI；不将终端操作计入自动任务。 |

默认数据目录：`%LOCALAPPDATA%\MIU\AI PET\Bridge326`，分为独立 `codex-home`、元数据 `index` 和 `tasks/<key>/{inputs,results}`。未选素材时从空目录开始；文件夹跳过点文件、隐藏/系统文件、链接、凭据类名称、构建缓存。上限 1500 个文件、256 MiB。打开文件时校验最终路径与硬链接数量。参考图从本任务快照选择，通过 localImage 发送。桥接不读取登录文件。

子进程使用独立 stdio；固定命名权限 profile 仅允许最小运行时和工作区读取、results 写入，关闭工具网络，禁用自动 shell、Computer Use、浏览器、插件、hooks、子代理。拒绝网络扩权、session 规则和外部 MCP；未知客户端请求返回协议错误。模型服务自身的网络连接由 Codex 负责。Skills 不证明其工具依赖已安装或可用。

协议依据：本机 Codex CLI 0.148.0，已运行 app-server --help 并生成默认和实验版 JSON schema。实验字段用于发送 permissions 和 runtimeWorkspaceRoots、校验 activePermissionProfile。官方参考：[App Server](https://developers.openai.com/codex/app-server/)、[权限配置](https://developers.openai.com/codex/permissions/)。不同 CLI 版本若不能确认边界，停止发 turn。

验证（2026-11-29）：桥接、测试和 WPF 窗口独立编译通过。Bridge326Checks.LocalAsync 覆盖输入范围、跨任务查询、索引重开、成果归属、跨轮次相同 item、历史去重、迟到响应、显式批准、变更失效及外部线程拒绝。审批、命令和工具协议用例不代替真实模型执行。

Bridge326Checks.LiveAsync 仅供显式验收，需指定全新空目录。实际取得 thread `01a227a8-1688-7bf2-bd58-60170a45f9be`、turn `01a227a8-16de-7313-a5fe-5f6ea9a26de0`，发现 12 个启用的 Skills。服务端持续报告 “Reconnecting... waiting for network”；60 秒后中断，收到 interrupted，再用新连接恢复了同一线程。没有成功的模型正文、模型生成文件或真实模型触发审批。

WPF 原生 QA：920×700 和 565×520 窗口，Skills 下拉、键盘焦点、创作提交、中断、刷新、历史去重及真实磁盘 PNG 预览。PNG 是明确的测试样本。整项目编译曾因并行编辑的 RenaissanceShell.cs 引用 VideoPage326 未定义而停止；未改该文件和打包流程。
