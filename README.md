<p align="center">
  <img src="assets/threadmark.svg" width="108" height="108" alt="Threadmark">
</p>

<h1 align="center">Threadmark · 拾序</h1>
<p align="center">A local-first Windows task tracker with linked follow-ups and a searchable timeline.</p>
<p align="center">Windows x64 &nbsp;·&nbsp; WPF &nbsp;·&nbsp; SQLite &nbsp;·&nbsp; 1.1.0</p>

拾序是一款本地运行的 Windows 事项管理工具。输入标题即可登记，之后随时补充进展。一件事需要分头处理时，可以创建多条后续，各自安排提醒、记录进展和结案，再从关系树回看整个过程。

## 从一件事开始

1. 按 **Ctrl + N** 新建事项，写下标题后按 Enter。
2. 在详情底部追加进展，按 **Ctrl + Enter** 保存到时间轴。
3. 选择 **创建后续**，输入下一件事。保存成功后原事项标为「有后续」。
4. 如果还需要并行处理另一件事，点击「来自」回到原事项，再创建一条后续。

例如，一份文档可以拆成三个独立的校对任务。

```text
文档校对            有后续
├─ 第一章           已经结束
├─ 第二章           等待反馈
└─ 第三章           处理中
```

## 图片与关系树

- 新建、编辑和创建后续时，可分别为详情和备注添加图片。在进展框可只提交图片，也可配文字。支持粘贴、拖入和文件多选。点击缩略图可切换、缩放、复制或保存原图。
- 「全部事项」默认按系列展开，点击箭头收起单个分支，也可以全部展开或收起。搜索时临时展开匹配项的上级。事项编号仅在详情底部显示。
- 有后续的事项由分支决定状态。全部直接后续已结束或已取消时，上级自动结束，逐级向上更新。取消的分支保留原状态，暂停的分支仍待处理。
- 「已经结束」按完整系列统计，一个系列只列一次。新增未完成的后续或重新开启分支会将整个系列移出归档，其他已完成的分支保持原状。
- 从 1.0 升级时会先在数据目录的「每日备份」中保留旧库副本，再更新关联状态。升级后请使用新版程序。完整备份包含图片，Excel 不包含图片文件。

## 常用功能

| 功能 | 用法 |
| --- | --- |
| 工作台 | 分开查看今日跟进、等待反馈、逾期和久未更新的事项 |
| 查找与筛选 | 按 Ctrl + K 搜索标题、标签、备注与历史进展，按日期和优先级筛选 |
| 多种视图 | 在列表、表格、看板、日历和关系树之间切换 |
| 本地存储 | 支持附件、回收站、单步撤销、每日快照和完整备份 |
| Excel | 预览后导入首张工作表，按日期拆分进展，导出事项及关联编号 |
| 多屏显示 | 适应不同缩放比例。按 Ctrl + Shift + Home 将窗口移到鼠标所在屏幕 |
| 工作回顾 | 汇总今天、近 7 天或近 30 天处理过的事项 |

## 构建和测试

在 Windows 11 x64 上使用 PowerShell 7 和 .NET Framework 4.8 自带的 C# 编译器构建。主程序不需要 Node.js、第三方数据库服务或网络连接。

```powershell
./build.ps1
./tests/Check.exe
./tests/Branches.exe
./release/拾序.exe
```

测试使用临时数据库和模拟记录。测试程序另支持 `--inspect` 和 `--displays`，后一项需要两台缩放比例不同的显示器。两种模式均需传入独立的测试输出前缀，不能指向已有数据。

图标源文件是 [threadmark.svg](assets/threadmark.svg)。常规构建使用已生成的多尺寸 `app.ico`。只有修改图标后，才需要安装 Node.js 和 `sharp`，然后运行 `./icon.ps1` 重新生成 ICO。

## 数据与可选接口

数据保存在当前 Windows 用户的本地应用数据目录中。数据库和备份未加密，请妥善保管。迁移到其他设备时，请使用「设置与数据」中的完整备份。Excel 导出不包括附件、草稿和回收站。

可选的 `ShixuBridge.exe` 提供本机 MCP 标准输入输出接口。默认关闭，启用后支持 `overview`、`list_items` 和 `get_item` 三个只读工具。接口不读取附件内容、草稿或回收站，也不监听网络端口。只连接可信的客户端，客户端可能将查询结果发送到外部服务。

## 代码结构

| 文件 | 职责 |
| --- | --- |
| `src/Core.cs`、`src/Sql.cs`、`src/Relations.cs` | 事项、分支、事务和数据访问 |
| `src/App.cs`、`src/Views.cs`、`src/Actions.cs` | 窗口导航、视图和用户操作 |
| `src/Outline.cs`、`src/Pictures.cs` | 关系树、分支展开及图片操作 |
| `src/Design.cs`、`src/Controls.cs`、`src/WindowPlacement.cs` | 视觉样式、矢量插图和多屏定位 |
| `src/Excel.cs` | 工作簿导入和导出 |
| `src/Bridge.cs` | 可选的只读 MCP 进程 |
