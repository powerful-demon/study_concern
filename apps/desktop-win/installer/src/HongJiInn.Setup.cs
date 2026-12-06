// 红极客栈 v0.8 安装程序（W15）。
//
// 编译方式见 installer\build-setup.ps1：用 Windows 自带的 .NET Framework 4.8 csc 编译，
// 把 payload.zip 作为嵌入资源打进同一个 exe；Windows 10/11 自带 Framework，目标机器
// 不需要预装 .NET 8 / SDK / Node。
//
// 安装内容：
//   - 程序文件 → %LOCALAPPDATA%\HongJiInn\app
//   - 首启内容库（3 章 / 60 关长课 approved + 60 题：C 20 + Python 20 + JavaScript 20）→ %LOCALAPPDATA%\HongJiInn\hongji.db（已存在则保留）
//   - 开始菜单 / 桌面快捷方式（失败只警告，不阻断）
// 只有「加入 docker-users」这一步会请求 UAC（可选）。
//
// 注意：本文件保持 C# 5 语法，兼容 in-box csc（不支持字符串插值 / 模式匹配 / using var 等）。

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;

namespace HongJiInn.Setup
{
    internal static class Program
    {
        private const string AppExeName = "HongJiInn.Desktop.exe";
        private const string PayloadResourceName = "payload.zip";
        private const string Version = "0.8.0";

        private static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            try
            {
                InstallOptions options = InstallOptions.Parse(args);
                return Run(options);
            }
            catch (OptionException ex)
            {
                Console.Error.WriteLine("[x] " + ex.Message);
                Console.Error.WriteLine("用法: HongJiInn-Setup.exe [--silent] [--force] [--no-shortcut] " +
                                        "[--no-launch] [--no-docker-prompt] [--dir <安装目录>] [--data-dir <数据目录>]");
                return 2;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("[x] 安装失败: " + ex.Message);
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
            Console.WriteLine();

            Stream payload = Assembly.GetExecutingAssembly().GetManifestResourceStream(PayloadResourceName);
            if (payload == null)
            {
                Console.Error.WriteLine("[x] 安装包损坏：找不到内嵌的 payload.zip");
                return 1;
            }

            if (File.Exists(Path.Combine(installDir, AppExeName)) && !options.Force)
            {
                if (options.Silent)
                {
                    Console.Error.WriteLine("[x] 已安装过；静默模式升级请加 --force");
                    return 1;
                }

                if (!Confirm("检测到已安装的红极客栈（" + installDir + "），覆盖升级？", true))
                {
                    Console.WriteLine("已取消安装。");
                    return 1;
                }
            }

            StopRunningApp();

            if (Directory.Exists(installDir))
            {
                Console.WriteLine("清理旧版本程序文件（学习数据不在这个目录，不受影响）…");
                Directory.Delete(installDir, true);
            }
            Directory.CreateDirectory(installDir);

            Console.WriteLine("解压程序文件…");
            int fileCount = ExtractPayload(payload, installDir);
            Console.WriteLine("  已写入 " + fileCount + " 个文件");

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
                }
            }

            if (!options.NoDockerPrompt && !options.Silent)
            {
                DockerUsersStep();
            }

            Console.WriteLine();
            Console.WriteLine("红极客栈 v" + Version + " 已安装到 " + installDir);
            Console.WriteLine("学习数据: " + Path.Combine(dataDir, "hongji.db") + "（升级/卸载都不会删除）");

            if (!options.NoLaunch)
            {
                string exe = Path.Combine(installDir, AppExeName);
                Console.WriteLine("启动红极客栈…");
                ProcessStartInfo psi = new ProcessStartInfo(exe);
                psi.WorkingDirectory = installDir;
                psi.UseShellExecute = true;
                Process.Start(psi);
            }

            return 0;
        }

        private static void Banner()
        {
            Console.WriteLine("==============================================");
            Console.WriteLine("  红极客栈 HongJi Inn · v" + Version + " 安装程序");
            Console.WriteLine("  60 关长课（3 章）· 60 题（C / Python / JavaScript 各 20）· 内置 Python + Node.js + 第三方库 · 本机判题 · 不需要预装 .NET");
            Console.WriteLine("==============================================");
            Console.WriteLine();
        }

        private static int ExtractPayload(Stream payload, string installDir)
        {
            int count = 0;
            string root = Path.GetFullPath(installDir + Path.DirectorySeparatorChar);
            using (ZipArchive archive = new ZipArchive(payload, ZipArchiveMode.Read))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name)) continue;
                    string destination = Path.GetFullPath(Path.Combine(installDir, entry.FullName));
                    if (!destination.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("安装包条目越界: " + entry.FullName);

                    string parent = Path.GetDirectoryName(destination);
                    if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                    entry.ExtractToFile(destination, true);
                    count++;
                }
            }
            return count;
        }

        private static void CopySeedDatabase(string installDir, string dataDir)
        {
            string target = Path.Combine(dataDir, "hongji.db");
            if (File.Exists(target))
            {
                Console.WriteLine("检测到已有学习数据，保留: " + target);
                return;
            }

            string seed = Path.Combine(Path.Combine(installDir, "seed"), "hongji.db");
            if (!File.Exists(seed))
            {
                Console.WriteLine("[!] 安装包里没有首启内容库，第一次启动会使用内置占位内容。");
                return;
            }

            Directory.CreateDirectory(dataDir);
            File.Copy(seed, target);
            Console.WriteLine("已写入首启内容库（60 关长课 + 60 题）: " + target);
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
        /// 安装向导的 docker-users 步骤（v0.8 仍保留）：普通用户运行 Docker 判题需要该组权限，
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
                }
                catch
                {
                    Console.WriteLine("[!] 红极客栈正在运行且无法关闭；请退出后重试。");
                }
            }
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
