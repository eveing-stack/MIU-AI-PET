# PSD / PSB 与个人自选文件迁移（V3.2.6）

## 文件工作区接线

在已授权的所选文件和应用控制的缩略图路径上调用 `DesignFormat326.Extract(path, thumb, ct)`；耗时 I/O 在后台线程执行。`thumb` 必须是目标 PNG；传 `null` 只取元数据。界面以返回的 `LocalResult326.Preview` 判断本次是否有图，不要因为目录已有旧缩略图就展示。渲染 `Summary`，按原始次序索引 `Chunks`，名称和混合键是文件数据，不是命令。`Limited` 是部分读取/不支持；取消向上传播。

读取范围：PSD 1 / PSB 2，尺寸、通道、位深、颜色模式、图层记录数（含组标记，不能当可见图层计数）、`luni` Unicode 名称、可确定的 ASCII 旧名及原始混合键。大文档以 64 位区段界限跳过图层像素、蒙版与外链；高位深图层可取 `Lr16` / `Lr32`。最多读 12000 条记录，索引前 1000 条；不尝试猜旧式非 ASCII 编码。

合成图：仅 RGB/灰度、8/16 位、原始或 PackBits RLE 的文档内合成颜色通道。解码预算 192 MiB，PNG 最长边 1024。16 位显示取高字节；额外通道不当透明度、不应用 ICC、不自行渲染图层/字体/智能对象。文件明确没有真实合成图、截断、ZIP/预测压缩、CMYK/Lab/32 位时不给出假预览。正确值应取原设计软件。参考：Adobe《Photoshop File Formats Specification》的 File Header、Image Resources、Layer and Mask Information、Image Data 章节。

## 个人附加 ZIP（独立于完整 Vault 备份）

- `MediaMigration326.Export(IEnumerable<Pick> selected, string dest, CancellationToken ct)`：文件选择器明确选入的原件/成果；每个 `new MediaMigration326.Pick(path, "original" /* 或 "output" */)` 仅对应一个文件。空选择拒绝，无目录递归，不自动读提示词、数据库、配置或凭据。只接受允许的媒体/设计/文档扩展名，文件内容由持有人审阅。
- `MediaMigration326.Inspect(zip)`：读取按 ID 分类的清单，不执行/预览附件；这是清单预览，文件内容须在 Restore 才逐项验证。界面默认不选。
- `MediaMigration326.Restore(zip, chosenIds, freshFolder, ct)`：先校验整包，最后将所选项提交到**全新**目录 `original|output/<id>/<叶文件名>`，不碰既有附件库或覆盖同名文件。重新关联由持有人另行选择。单文件 2 GiB、整包 3 GiB、最多 512 项。SHA-256 用于检错，不是数字签名，也不能验证发送者。个人 ZIP 不得进入 Source、Portable 或公开交付。

`DesignFormat326Checks.Run(scratch)` 可从隔离 QA 入口直接运行，目录留作证据。测试覆盖 PSD/PSB/Unicode/混合键、精确像素、损坏和无合成图、取消、自选附件恢复及失败回滚。另用 psd-tools 项目公开样本（提交 `b5637927626c7e577ffb5b8925901fc9d06c69f9`）验证 `2layers.psd`、`2layers.psb`、`16bit5x5.psb`、`0layers.psb`。2layers.psd 的完整预览像素另与 Pillow 独立 PSD 解码逐像素相同。样本和用户文件均不加入发行清单。
