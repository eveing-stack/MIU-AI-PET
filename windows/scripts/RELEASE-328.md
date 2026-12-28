# 历史打包流程 · Legacy packaging workflow

> 公开版请使用 [Windows 构建说明](../README.md) 中的 `windows/Build.ps1`。下面的历史流程依赖单独的打包工作区、完整素材和旧版测试环境，不能在公开仓库直接运行。
>
> For this public checkout, follow the [Windows build guide](../README.md). The older packaging pipeline below needs a separate release workspace, reserved media and legacy test fixtures.

在共享源码冻结后，用 PowerShell 7、Python 3.11+ 和项目已锁定的本机工具运行。先审阅新增源码、安装清单、依赖、原生形象和测试输出；保留既有产品名、数据根、卸载键和两个原生宠物文件。此流程不会启动安装器。

```powershell
$root=(Resolve-Path .).Path
$ws=$env:MIU_RELEASE_WORKSPACE
$run=(Get-Content -LiteralPath "$ws/work/petbuild/living-current.txt" -Raw).Trim()
$job=Join-Path $run ('freeze-'+[guid]::NewGuid().ToString('N'))
$qa=Join-Path $job 'qa'; $app=Join-Path $job 'publish'
New-Item -ItemType Directory -Path $qa | Out-Null
& "$root/scripts/Build-Living328.ps1" -Workspace $ws -Output $app
$id=(& "$root/scripts/Publish.ps1" -Workspace $ws -Payload $app -Inspect | Out-String) | ConvertFrom-Json
$id | ConvertTo-Json | Set-Content "$qa/build-identity.json" -Encoding utf8NoBOM
& "$root/scripts/Test-LivingMigration.ps1" -Assembly "$app/MIU-AI-PET.dll" -Scratch "$qa/migration328" -LegacyAssembly "$ws/work/petbuild/app/MIU-AI-PET.dll"
```

构建脚本用指纹匹配的基础运行库和编译工具，重新编译当前所有业务源码，从项目复制角色和脚本。旧业务 DLL、安装包、备份、便携包均不是输入。常规 SDK 可使用 Build.ps1，其 SDK 所需许可/图标必须通过相同 Publish -Inspect 校验。源清单为逐项白名单；有新源码时先审核并添加到 scripts/release-source.txt，不能放开通配符。每次冻结使用全新目录。新包不允许把旧版备份换个文件名当成交付。

在隔离测试档案上，由父任务用同一载荷完成 --version、--self-test、--renaissance-qa 和 Living 专项，分别提供 self/self.json、renaissance/result.json、living328/result.json。专项覆盖主动提醒、贴纸导入显示和原生形象、权限隔离、独立 Windows VM 安装/升级/卸载；不能在工作机器关闭用户应用或试装。结果未完成时停在指纹阶段。正式审批前将专项结果和指纹对应；迁移报告必须含该载荷业务 DLL 的 SHA-256。

```powershell
& "$root/scripts/Approve-Release326.ps1" -Evidence $qa -CompanionReport 'living328/result.json' -Reviewed
& "$root/scripts/Publish.ps1" -Workspace $ws -Payload $app -Evidence $qa -Output "$job/public" -NoDesktop
```

公开目录提供 Setup、Portable、Source 和 Native，source-files.sha256.json / payload-files.sha256.json 按文件列摘要，checksums.sha256 覆盖发布目录，release-evidence-summary.json 仅公开证据摘要。个人完整备份单独私存；complete_private_release.py 只在持有人已实际恢复验收且指定公开目录、12 份已审文档、个人完整备份和全新私存目的地后调用。迁移验收样本不能充当私人交付。安装包是本地校验的未签名 Windows 包。
