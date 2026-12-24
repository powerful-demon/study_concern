// 红极客栈 v0.13.1 安装程序（W17 → W20）。
//
// 编译方式见 installer\build-setup.ps1：用 Windows 自带的 .NET Framework 4.8 csc 编译，
// 把 payload.zip 作为嵌入资源打进同一个 exe；Windows 10/11 自带 Framework，目标机器
// 不需要预装 .NET 8 / SDK / Node。
//
// 安装内容：
//   - 程序文件 → %LOCALAPPDATA%\HongJiInn\app
//   - 首启内容库（16 章 316 关 + 60 题 + 768 道阅读自测 + 160 个语言变体）→ %LOCALAPPDATA%\HongJiInn\hongji.db（已存在则保留）
//   - 开始菜单 / 桌面快捷方式（失败只警告，不阻断）
// 只有「加入 docker-users」这一步会请求 UAC（可选）。
//
// 注意：本文件保持 C# 5 语法，兼容 in-box csc（不支持字符串插值 / 模式匹配 / using var 等）。
// v0.11.1 修复「双击后窗口一闪就关」：
//   1) 任何异常都写 setup.log，并在交互模式下弹 MessageBox + 等待按键，不再静默退出；
//   2) 不再整目录删除旧版程序（锁文件会让安装直接失败），改为覆盖安装；
//   3) 解压支持 \\?\ 长路径，并给被占用文件 3 次重试；
//   4) 安装前检查磁盘空间；64 位进程运行，避免 190 MB 安装包在 32 位地址空间里 OOM。
// v0.12.0：安装器逻辑不变，只更新内置应用与知识库（同步 fstudy 16 本手册 + 红极客栈实战 = 17 本；
//   新增 C++ / Python 爬虫 / 算法 / C 语言算法 4 条学习路径共 80 关；前端改为极简白主题）。
// v0.12.1：安装器逻辑不变；修复已归档（retired）旧关被计入完成数；修复本机 gcc 与内置 Node/Python 执行时
//   继承不可用临时目录导致编译/运行失败的问题（统一改用隔离工作目录下的可写 tmp），语言变体等其余内容不变。
// v0.13.1：安装器逻辑不变；修复 Windows 上 Docker 真判题脚本因 CRLF 使 Linux /bin/sh 无法识别 fi 的问题
//   （C 题在 Docker 可用时实际以 mode=docker 判题）。

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace HongJiInn.Setup
{
    internal static class Program
    {
        private const string AppExeName = "HongJiInn.Desktop.exe";
        private const string PayloadResourceName = "payload.zip";
        private const string Version = "0.13.1";
        private const long RequiredFreeBytes = 800L * 1024 * 1024;

        private static string _logPath = "";
        private static bool _interactive = true;

        private static int Main(string[] args)
        {
            try { Console.OutputEncoding = new UTF8Encoding(false); } catch { /* 没有控制台时忽略 */ }

            InstallOptions options = null;
            try
            {
                options = InstallOptions.Parse(args);
                _interactive = !options.Silent;
                _logPath = PrepareLogPath();
                Log("=== 红极客栈安装程序 v" + Version + " ===");
                Log("args: " + string.Join(" ", args));
                Log("OS: " + Environment.OSVersion + " / " + (Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit")
                    + " / process64=" + Environment.Is64BitProcess);
                Log("BaseDir: " + AppDomain.CurrentDomain.BaseDirectory);
                return Run(options);
            }
            catch (OptionException ex)
            {
                Console.Error.WriteLine("[x] " + ex.Message);
                Console.Error.WriteLine("用法: HongJiInn-Setup.exe [--silent] [--force] [--no-shortcut] " +
                                        "[--no-launch] [--no-docker-prompt] [--dir <安装目录>] [--data-dir <数据目录>]");
                PauseIfInteractive();
                return 2;
            }
            catch (Exception ex)
            {
                Log("FATAL: " + ex);
                ShowError(ex.Message);
                return 1;
            }
        }

        private static int Run(InstallOptions options)
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string installDir = options.InstallDir != null
                ? options.InstallDir
                : Path.Combine(Path.Combine(localAppData, "HongJiInn"), "app");
            string dataDir = options.DataDir != null
                ? options.DataDir
                : Path.Combine(localAppData, "HongJiInn");

            Banner();
            Console.WriteLine("安装目录: " + installDir);
            Console.WriteLine("数据目录: " + dataDir);
            Console.WriteLine("安装日志: " + _logPath);
            Console.WriteLine();
            Log("installDir=" + installDir);
            Log("dataDir=" + dataDir);

            Stream payload = Assembly.GetExecutingAssembly().GetManifestResourceStream(PayloadResourceName);
            if (payload == null)
            {
                throw new InvalidOperationException("安装包损坏：找不到内嵌的 payload.zip（请重新下载安装包）");
            }
            Log("payload bytes=" + payload.Length);

            // v0.11.2：v0.11.0 升级时删除过旧 app 目录，Windows 可能让它处于 delete-pending，
            // 再创建同名目录会报「访问被拒绝」。这里先探测可写性，失败就自动换一个目录。
            string requestedDir = installDir;
            installDir = ResolveInstallDir(installDir, options.InstallDir == null);
            if (!string.Equals(requestedDir, installDir, StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine("原安装目录不可写，已改用: " + installDir);
            }

            CheckFreeSpace(installDir);

            if (File.Exists(Path.Combine(installDir, AppExeName)) && !options.Force)
            {
                if (options.Silent)
                {
                    throw new InvalidOperationException("已安装过；静默模式升级请加 --force");
                }

                if (!Confirm("检测到已安装的红极客栈（" + installDir + "），覆盖升级？", true))
                {
                    Console.WriteLine("已取消安装。");
                    Log("用户取消覆盖升级");
                    return 1;
                }
            }

            StopRunningApp();

            Console.WriteLine("准备安装目录（覆盖安装，不删除学习数据）…");
            Directory.CreateDirectory(installDir);

            Console.WriteLine("解压程序文件…");
            int fileCount = ExtractPayload(payload, installDir);
            Console.WriteLine("  已写入 " + fileCount + " 个文件");
            Log("extracted files=" + fileCount);

            CopySeedDatabase(installDir, dataDir);

            if (!options.NoShortcut)
            {
                try
                {
                    CreateShortcuts(installDir);
                    Console.WriteLine("已创建开始菜单 / 桌面快捷方式。");
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[!] 创建快捷方式失败（不影响使用）: " + ex.Message);
                    Log("shortcut warning: " + ex.Message);
                }
            }

            if (!options.NoDockerPrompt && !options.Silent)
            {
                DockerUsersStep();
            }

            Console.WriteLine();
            Console.WriteLine("红极客栈 v" + Version + " 已安装到 " + installDir);
            Console.WriteLine("学习数据: " + Path.Combine(dataDir, "hongji.db") + "（升级/卸载都不会删除）");
            Log("install complete");

            if (_interactive)
            {
                try
                {
                    MessageBox.Show("红极客栈 v" + Version + " 已安装完成。\n\n安装目录：\n" + installDir +
                                    "\n\n学习数据：\n" + Path.Combine(dataDir, "hongji.db") +
                                    "\n\n（升级/卸载都不会删除学习数据）",
                        "红极客栈 · 安装完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch { /* 没有桌面会话时忽略 */ }
            }

            if (!options.NoLaunch)
            {
                try
                {
                    string exe = Path.Combine(installDir, AppExeName);
                    Console.WriteLine("启动红极客栈…");
                    ProcessStartInfo psi = new ProcessStartInfo(exe);
                    psi.WorkingDirectory = installDir;
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                }
                catch (Exception ex)
                {
                    Log("launch warning: " + ex.Message);
                    Console.WriteLine("[!] 已安装，但启动失败：" + ex.Message);
                    if (_interactive)
                        MessageBox.Show("已安装完成，但启动失败：\n\n" + ex.Message, "红极客栈",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }

            return 0;
        }

        private static void Banner()
        {
            Console.WriteLine("==============================================");
            Console.WriteLine("  红极客栈 HongJi Inn · v" + Version + " 安装程序");
            Console.WriteLine("  16 章 316 关 · 60 题 · 知识库 17 本 · 内置 Python + Node.js + 第三方库 · 本机判题 · 不需要预装 .NET");
            Console.WriteLine("==============================================");
            Console.WriteLine();
        }

        private static string ResolveInstallDir(string preferred, bool allowFallback)
        {
            var candidates = new List<string> { preferred };
            if (allowFallback)
            {
                string parent = Path.GetDirectoryName(preferred);
                if (!string.IsNullOrEmpty(parent))
                {
                    candidates.Add(Path.Combine(parent, "app-" + Version));
                    candidates.Add(Path.Combine(parent, "app-" + DateTime.Now.ToString("yyyyMMdd-HHmmss")));
                }
            }

            Exception last = null;
            foreach (var dir in candidates)
            {
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    try
                    {
                        Directory.CreateDirectory(dir);
                        string probe = Path.Combine(dir, ".write-probe");
                        File.WriteAllText(probe, "ok");
                        File.Delete(probe);
                        if (!string.Equals(dir, preferred, StringComparison.OrdinalIgnoreCase))
                        {
                            Console.WriteLine("[!] 原安装目录不可写（可能被旧进程占用），改用: " + dir);
                            Log("install dir fallback: " + dir);
                        }
                        else
                        {
                            Log("install dir ok: " + dir);
                        }
                        return dir;
                    }
                    catch (UnauthorizedAccessException ex) { last = ex; }
                    catch (IOException ex) { last = ex; }
                    System.Threading.Thread.Sleep(400);
                }
                Log("install dir not writable: " + dir + " -> " + (last == null ? "unknown" : last.Message));
            }

            throw new IOException(
                "无法创建安装目录（原目录可能被旧进程占用或没有写权限）。\n" +
                "请先重启电脑后重试；或者解压免安装绿色版，双击「启动红极客栈.cmd」。\n" +
                "最后错误: " + (last == null ? "unknown" : last.Message), last);
        }

        private static void CheckFreeSpace(string installDir)
        {
            try
            {
                string root = Path.GetPathRoot(Path.GetFullPath(installDir));
                if (string.IsNullOrWhiteSpace(root)) return;
                DriveInfo drive = new DriveInfo(root);
                Log("free bytes=" + drive.AvailableFreeSpace);
                if (drive.AvailableFreeSpace < RequiredFreeBytes)
                {
                    throw new IOException("磁盘空间不足：安装约需要 800 MB，当前可用 " +
                                          (drive.AvailableFreeSpace / 1024 / 1024) + " MB。请清理磁盘后重试。");
                }
            }
            catch (IOException) { throw; }
            catch (Exception ex)
            {
                Log("free space check skipped: " + ex.Message);
            }
        }

        private static int ExtractPayload(Stream payload, string installDir)
        {
            int count = 0;
            string root = Path.GetFullPath(installDir).TrimEnd(Path.DirectorySeparatorChar)
                          + Path.DirectorySeparatorChar;
            using (ZipArchive archive = new ZipArchive(payload, ZipArchiveMode.Read))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name)) continue;

                    string relative = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
                    if (relative.IndexOf("..", StringComparison.Ordinal) >= 0 || Path.IsPathRooted(relative))
                        throw new InvalidOperationException("安装包条目越界: " + entry.FullName);

                    string candidate = Path.Combine(root, relative);
                    if (!candidate.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("安装包条目越界: " + entry.FullName);

                    string parent = Path.GetDirectoryName(candidate);
                    if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(ToLongPath(parent));

                    string destination = ToLongPath(candidate);
                    ExtractWithRetry(entry, destination);
                    count++;
                }
            }
            return count;
        }

        private static void ExtractWithRetry(ZipArchiveEntry entry, string destination)
        {
            Exception last = null;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    entry.ExtractToFile(destination, true);
                    return;
                }
                catch (UnauthorizedAccessException ex) { last = ex; }
                catch (IOException ex) { last = ex; }

                System.Threading.Thread.Sleep(300);
            }
            throw new IOException("解压失败（文件被占用？）: " + entry.FullName + " -> " + destination +
                                  "；请关闭红极客栈 / 杀毒软件后重试。", last);
        }

        /// <summary>超过 240 字符的路径加 \\?\ 前缀，绕过 MAX_PATH；安装包里的 node_modules 深层路径会用到。</summary>
        private static string ToLongPath(string path)
        {
            if (path.Length < 240) return path;
            if (path.StartsWith(@"\\?\", StringComparison.Ordinal)) return path;
            if (path.StartsWith(@"\\", StringComparison.Ordinal)) return @"\\?\UNC\" + path.Substring(2);
            return @"\\?\" + path;
        }

        private static void CopySeedDatabase(string installDir, string dataDir)
        {
            string target = Path.Combine(dataDir, "hongji.db");
            if (File.Exists(target))
            {
                Console.WriteLine("检测到已有学习数据，保留: " + target);
                Log("seed kept: " + target);
                return;
            }

            string seed = Path.Combine(Path.Combine(installDir, "seed"), "hongji.db");
            if (!File.Exists(seed))
            {
                Console.WriteLine("[!] 安装包里没有首启内容库，第一次启动会使用内置占位内容。");
                Log("seed missing");
                return;
            }

            Directory.CreateDirectory(dataDir);
            File.Copy(seed, target);
            Console.WriteLine("已写入首启内容库（316 关 / 60 题 / 768 道阅读自测 / 160 个语言变体）: " + target);
            Log("seed copied: " + target);
        }

        private static void CreateShortcuts(string installDir)
        {
            string exe = Path.Combine(installDir, AppExeName);
            string uninstall = Path.Combine(installDir, "uninstall.cmd");
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) throw new InvalidOperationException("WScript.Shell 不可用");
            object shell = Activator.CreateInstance(shellType);

            string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            string startFolder = Path.Combine(programs, "红极客栈");
            Directory.CreateDirectory(startFolder);
            CreateShortcut(shell, shellType, Path.Combine(startFolder, "红极客栈.lnk"),
                exe, installDir, exe, "红极客栈 · 每天跑通一点");
            if (File.Exists(uninstall))
            {
                CreateShortcut(shell, shellType, Path.Combine(startFolder, "卸载红极客栈.lnk"),
                    uninstall, installDir, exe, "卸载红极客栈（保留学习数据）");
            }

            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (!string.IsNullOrWhiteSpace(desktop))
            {
                CreateShortcut(shell, shellType, Path.Combine(desktop, "红极客栈.lnk"),
                    exe, installDir, exe, "红极客栈 · 每天跑通一点");
            }
        }

        private static void CreateShortcut(object shell, Type shellType, string linkPath, string target,
            string workingDir, string iconPath, string description)
        {
            object shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null,
                shell, new object[] { linkPath });
            Type shortcutType = shortcut.GetType();
            shortcutType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { target });
            shortcutType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workingDir });
            shortcutType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { iconPath + ",0" });
            shortcutType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { description });
            shortcutType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, new object[0]);
        }

        /// <summary>
        /// 安装向导的 docker-users 步骤：普通用户运行 Docker 判题需要该组权限，
        /// 否则每次判题都要过 UAC，或只能降级本机 gcc。
        /// </summary>
        private static void DockerUsersStep()
        {
            bool exists;
            string output;
            RunCapture("net.exe", "localgroup docker-users", out exists, out output);
            if (!exists)
            {
                Console.WriteLine("[i] 未检测到 docker-users 组（没装 Docker Desktop 时可跳过）；判题会自动降级本机 gcc。");
                return;
            }

            string user = Environment.UserName;
            if (output.IndexOf(user, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Console.WriteLine("[i] 当前用户 " + user + " 已在 docker-users 组。");
                return;
            }

            Console.WriteLine();
            Console.WriteLine("Docker 判题需要当前用户在 docker-users 组里（否则判题会降级本机 gcc）。");
            if (!Confirm("现在把当前用户加入 docker-users 组？（需要管理员确认，推荐）", true))
            {
                Console.WriteLine("[i] 已跳过；以后可以在「我的」页按环境体检提示手动加入。");
                return;
            }

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("net.exe",
                    "localgroup docker-users \"" + user + "\" /add");
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                using (Process process = Process.Start(psi))
                {
                    if (process != null) process.WaitForExit();
                }
                Console.WriteLine("[i] 已提交。组成员变更需要重新登录后生效。");
            }
            catch (Exception ex)
            {
                Console.WriteLine("[!] 加入 docker-users 失败（可稍后手动执行 net localgroup docker-users " +
                                  user + " /add）: " + ex.Message);
            }
        }

        private static void RunCapture(string fileName, string arguments, out bool exists, out string output)
        {
            exists = false;
            output = string.Empty;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(fileName, arguments);
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.CreateNoWindow = true;
                using (Process process = Process.Start(psi))
                {
                    if (process == null) return;
                    string stdout = process.StandardOutput.ReadToEnd();
                    string stderr = process.StandardError.ReadToEnd();
                    process.WaitForExit(5000);
                    exists = process.ExitCode == 0;
                    output = stdout + stderr;
                }
            }
            catch
            {
                exists = false;
                output = string.Empty;
            }
        }

        private static void StopRunningApp()
        {
            Process[] processes = Process.GetProcessesByName("HongJiInn.Desktop");
            foreach (Process process in processes)
            {
                try
                {
                    process.Kill();
                    process.WaitForExit(3000);
                    Console.WriteLine("已关闭正在运行的红极客栈。");
                    Log("killed running app pid=" + process.Id);
                }
                catch
                {
                    Console.WriteLine("[!] 红极客栈正在运行且无法关闭；请退出后重试。");
                    Log("kill app failed pid=" + process.Id);
                }
            }
            if (processes.Length > 0) System.Threading.Thread.Sleep(800);
        }

        private static string PrepareLogPath()
        {
            var candidates = new List<string>();
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrWhiteSpace(local))
                candidates.Add(Path.Combine(Path.Combine(local, "HongJiInn"), "logs", "setup.log"));
            candidates.Add(Path.Combine(Path.GetTempPath(), "HongJiInn-Setup.log"));
            foreach (var path in candidates)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.AppendAllText(path, "", Encoding.UTF8);
                    return path;
                }
                catch { /* 试下一个 */ }
            }
            return Path.Combine(Path.GetTempPath(), "HongJiInn-Setup.log");
        }

        private static void Log(string message)
        {
            try
            {
                if (string.IsNullOrEmpty(_logPath)) return;
                File.AppendAllText(_logPath,
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + message + Environment.NewLine,
                    new UTF8Encoding(false));
            }
            catch { /* 日志失败不阻断安装 */ }
        }

        private static void ShowError(string message)
        {
            Console.Error.WriteLine("[x] 安装失败: " + message);
            Console.Error.WriteLine("安装日志: " + _logPath);
            Console.Error.WriteLine("请把这段文字或日志文件发给开发者。");
            if (_interactive)
            {
                try
                {
                    MessageBox.Show("安装失败：\n\n" + message + "\n\n安装日志：\n" + _logPath,
                        "红极客栈 v" + Version + " 安装程序", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                catch { /* 没有桌面会话时忽略 */ }
                PauseIfInteractive();
            }
        }

        private static void PauseIfInteractive()
        {
            if (!_interactive) return;
            try
            {
                Console.WriteLine();
                Console.WriteLine("按任意键关闭此窗口…");
                Console.ReadKey(true);
            }
            catch { /* 没有控制台时忽略 */ }
        }

        private static bool Confirm(string question, bool defaultYes)
        {
            while (true)
            {
                Console.Write(question + " [" + (defaultYes ? "Y/n" : "y/N") + "] ");
                string answer = Console.ReadLine();
                if (answer == null) return defaultYes;
                answer = answer.Trim().ToLowerInvariant();
                if (answer.Length == 0) return defaultYes;
                if (answer == "y" || answer == "yes" || answer == "是") return true;
                if (answer == "n" || answer == "no" || answer == "否") return false;
                Console.WriteLine("请输入 y 或 n。");
            }
        }
    }

    internal sealed class InstallOptions
    {
        public bool Silent;
        public bool Force;
        public bool NoShortcut;
        public bool NoLaunch;
        public bool NoDockerPrompt;
        public string InstallDir;
        public string DataDir;

        public static InstallOptions Parse(string[] args)
        {
            InstallOptions options = new InstallOptions();
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--silent": options.Silent = true; break;
                    case "--force": options.Force = true; break;
                    case "--no-shortcut": options.NoShortcut = true; break;
                    case "--no-launch": options.NoLaunch = true; break;
                    case "--no-docker-prompt": options.NoDockerPrompt = true; break;
                    case "--dir":
                        options.InstallDir = NextValue(args, ref i, "--dir");
                        break;
                    case "--data-dir":
                        options.DataDir = NextValue(args, ref i, "--data-dir");
                        break;
                    default:
                        throw new OptionException("未知参数: " + args[i]);
                }
            }

            if (options.InstallDir != null) options.InstallDir = Path.GetFullPath(options.InstallDir);
            if (options.DataDir != null) options.DataDir = Path.GetFullPath(options.DataDir);
            if (options.Silent) options.NoDockerPrompt = true;
            return options;
        }

        private static string NextValue(string[] args, ref int i, string name)
        {
            if (i + 1 >= args.Length) throw new OptionException(name + " 缺少参数");
            return args[++i];
        }
    }

    internal sealed class OptionException : Exception
    {
        public OptionException(string message) : base(message) { }
    }
}
