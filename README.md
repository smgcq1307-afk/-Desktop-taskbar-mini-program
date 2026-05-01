# DailyTaskBar

DailyTaskBar 是一个轻量的 Windows 桌面任务栏小工具，用来规划每天要做的任务。

## 功能

- 透明无边框窗口，默认停靠在屏幕右侧。
- 添加、完成、删除任务。
- 任务自动保存到 `%APPDATA%\DailyTaskBar\state.json`，重启电脑后仍会保留。
- 默认开启当前用户的开机自启，可在托盘菜单里关闭或重新开启。
- 托盘菜单支持显示/隐藏、保持置顶、锁定位置、鼠标穿透和退出。
- 鼠标穿透开启后，窗口不会挡住你操作桌面程序。

## 环境要求

- Windows 10 / Windows 11
- .NET 8 SDK 或更高版本

## 本地运行

```powershell
dotnet run --project .\DailyTaskBar.csproj
```

## 打包 exe

```powershell
.\publish.ps1
```

生成的 exe 位于：

```text
artifacts\publish\win-x64\DailyTaskBar.exe
```

## 上传 GitHub

推荐只提交源码和项目文件，不提交 `bin/`、`obj/`、`artifacts/` 这些本地编译产物。

```powershell
git init
git add .
git commit -m "Initial commit"
git branch -M main
git remote add origin https://github.com/<your-name>/<your-repo>.git
git push -u origin main
```
