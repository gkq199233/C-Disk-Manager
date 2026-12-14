C盘智能管家 V1.0（免Python构建版）

这是一个 Windows Forms 项目，使用 GitHub Actions 云端 Windows 构建，不需要在你的电脑安装 Python 或 .NET SDK。

如何取得 EXE：
1. 登录 GitHub 并创建一个新的空仓库（Repository）。
2. 将本压缩包解压，把里面所有文件和 .github 文件夹上传到仓库根目录。
   注意：必须保留 .github/workflows/build.yml 的目录结构。
3. 打开仓库的 Actions 页面。
4. 选择 “Build Windows EXE” 工作流，点击 “Run workflow”。
5. 等待运行成功（绿色勾号）。
6. 在该次运行页面底部的 Artifacts 区域，下载 “C盘智能管家-Windows-x64”。
7. 解压后即可得到 C盘智能管家.exe，双击运行。

程序安全范围：
- 只检查 C 盘上的用户临时目录、Windows Temp、Windows 错误报告目录、Edge/Chrome 默认配置缓存目录（存在时）。
- 只处理最后修改时间超过 7 天的普通文件。
- 不跟随目录联接/重解析点。
- 不碰 Cookie、浏览器登录态、浏览历史。
- 不扫描或删除桌面、文档、下载、游戏、存档、Mod、软件安装目录、Codex、Python 开发环境。
- 不修改注册表、不结束进程、不执行 Windows Update 组件清理。
- 清理前会再次确认；权限不足或文件占用时跳过。

说明：
- 此项目包不是已编译的 EXE。EXE 由 GitHub Actions 的 Windows 构建机生成。
- GitHub Actions 需要登录 GitHub；公开仓库的标准 GitHub-hosted Actions 使用额度和政策以 GitHub 当前规则为准。
- 当前版本是基础安全版，没有管理员提权逻辑；部分系统目录权限不足时会跳过。若要清理 Windows Temp 等受保护目录，可右键 EXE“以管理员身份运行”。
