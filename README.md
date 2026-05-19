# FocusKeeper - 窗口焦点保持工具

一个用于保持指定窗口始终获得焦点的 Windows 桌面应用程序。

## 功能特性

- **窗口选择** - 通过交互式窗口列表选择要保护的窗口
- **焦点保护** - 持续监控并自动恢复目标窗口的焦点
- **强制置顶** - 可选功能，将目标窗口始终置于最前
- **热键支持**:
  - `F6` - 切换保护状态
  - `F7` - 切换置顶状态
- **窗口预览** - 选择窗口前可预览目标窗口
- **无打扰提示** - 使用 Toast 通知代替弹窗，无提示音

## 系统要求

- Windows 操作系统
- .NET 10.0 Runtime

## 使用方法

1. **启动程序** - 运行 FocusKeeper.exe
2. **选择窗口** - 点击"1. 选择窗口"，在弹出的窗口列表中选择目标窗口
3. **开始保护** - 点击"2. 开始保护"启动焦点保护
4. **可选设置** - 勾选"强制窗口始终置顶"可让窗口保持在最前

## 项目结构

```
FocusKeeper/
├── Program.cs              # 程序入口
├── FocusKeeperForm.cs      # 主窗体逻辑
├── FocusKeeperForm.Designer.cs  # 设计器代码
├── WindowSelectorForm.cs   # 窗口选择器
├── WindowsHook.cs          # Windows 钩子类
├── FocusKeeper.csproj      # 项目文件
└── README.md               # 说明文档
```

## 技术实现

- **Windows Forms** - 图形界面框架
- **P/Invoke** - 调用 Windows API 实现焦点控制
- **Windows Hook** - 监控系统消息以检测焦点变化
- **Timer** - 定期检查并恢复窗口焦点

## 许可证

MIT License