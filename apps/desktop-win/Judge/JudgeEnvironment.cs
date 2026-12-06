namespace HongJiInn.Desktop.Judge;

/// <summary>环境体检的一行：名称、是否通过、说明（LB-7）。</summary>
public sealed record JudgeCheck(string Name, bool Ok, string Detail);

/// <summary>
/// 判题环境体检结果：Docker 守护进程、docker-users 组、镜像、本机 gcc。
/// 首版单人桌面，检查结果不做安全决策，只用于「如实告诉用户现在走哪条链路」。
/// </summary>
public sealed class JudgeEnvironmentReport
{
    public bool DockerCli { get; init; }
    public string DockerCliDetail { get; init; } = string.Empty;

    public bool DockerDaemon { get; init; }
    public string DockerDaemonDetail { get; init; } = string.Empty;

    public bool DockerUsersGroup { get; init; }
    public string DockerUsersDetail { get; init; } = string.Empty;

    public bool DockerImage { get; init; }
    public string DockerImageDetail { get; init; } = string.Empty;

    public bool LocalGcc { get; init; }
    public string LocalGccDetail { get; init; } = string.Empty;

    /// <summary>W13：内置 Python 运行时（pandas / FastAPI / httpx）。</summary>
    public bool PythonFound { get; init; }
    public string PythonVersion { get; init; } = string.Empty;
    public bool PythonPackages { get; init; }
    public string PythonDetail { get; init; } = string.Empty;

    /// <summary>W14：内置 Node.js 运行时（JavaScript 学习轨道）。</summary>
    public bool NodeFound { get; init; }
    public string NodeVersion { get; init; } = string.Empty;
    public string NodeDetail { get; init; } = string.Empty;

    /// <summary>docker / local / none。</summary>
    public required string Mode { get; init; }

    /// <summary>状态栏一行摘要。</summary>
    public required string Summary { get; init; }

    /// <summary>短原因（如「Docker 权限不足」「Docker 缺镜像 gcc:13」），用于降级提示。</summary>
    public required string DockerStatus { get; init; }

    public required List<JudgeCheck> Checks { get; init; }

    public DateTime CheckedAt { get; init; } = DateTime.Now;

    public bool DockerReady => DockerDaemon && DockerImage;
}

/// <summary>
/// LB-7 环境体检：检查 Docker 是否运行、docker-users 组权限、gcc:13 镜像是否就绪、
/// 本机 gcc 是否可用。结果缓存，设置页可手动重新检测。
/// </summary>
public static class JudgeEnvironment
{
    public const string DockerImage = "gcc:13";
    private const string DockerImageInspectFormat = "{{.Id}}";

    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static JudgeEnvironmentReport? _cached;

    public static JudgeEnvironmentReport? Cached => _cached;

    public static Task<JudgeEnvironmentReport> GetAsync() =>
        _cached is not null ? Task.FromResult(_cached) : RefreshAsync();

    public static async Task<JudgeEnvironmentReport> RefreshAsync()
    {
        await Gate.WaitAsync();
        try
        {
            var report = await CheckAsync();
            _cached = report;
            Log(report);
            return report;
        }
        finally
        {
            Gate.Release();
        }
    }

    private static async Task<JudgeEnvironmentReport> CheckAsync()
    {
        var dockerExe = FindDocker();
        var gccExe = ProcessRunner.FindGcc();

        // 1) Docker CLI
        var dockerCli = false;
        var dockerCliDetail = "未找到 docker 命令（PATH 与常见安装目录都没有）";
        if (dockerExe is not null)
        {
            var version = await ProcessRunner.RunAsync(dockerExe, new[] { "--version" }, null, null, 3000);
            dockerCli = version.ExitCode == 0;
            dockerCliDetail = dockerCli
                ? FirstLine(version.Stdout, dockerExe)
                : $"docker --version 失败：{FirstLine(version.Text, "无输出")}";
        }

        // 2) 守护进程：docker info 能拿到 ServerVersion 才算真的可用
        var dockerDaemon = false;
        var dockerDaemonDetail = dockerExe is null ? "未安装 Docker" : "未检测";
        if (dockerCli)
        {
            var info = await ProcessRunner.RunAsync(
                dockerExe!, new[] { "info", "--format", "{{.ServerVersion}}" }, null, null, 4000);
            if (info.ExitCode == 0 && !string.IsNullOrWhiteSpace(info.Stdout))
            {
                dockerDaemon = true;
                dockerDaemonDetail = $"守护进程可用（Server {info.Stdout.Trim()}）";
            }
            else
            {
                var raw = FirstLine(info.Text, "无输出");
                dockerDaemonDetail = raw.Contains("permission denied", StringComparison.OrdinalIgnoreCase)
                                     || raw.Contains("access is denied", StringComparison.OrdinalIgnoreCase)
                                     || raw.Contains("拒绝访问", StringComparison.Ordinal)
                    ? "权限不足：当前账户无权访问 Docker 命名管道（需加入 docker-users 组或提权）"
                    : raw.Contains("cannot connect", StringComparison.OrdinalIgnoreCase)
                      || raw.Contains("error during connect", StringComparison.OrdinalIgnoreCase)
                      || raw.Contains("Is the docker daemon running", StringComparison.OrdinalIgnoreCase)
                      || raw.Contains("找不到", StringComparison.Ordinal)
                      || raw.Contains("pipe", StringComparison.OrdinalIgnoreCase)
                        ? "守护进程未运行（先启动 Docker Desktop）"
                        : $"docker info 失败：{raw}";
            }
        }

        // 3) docker-users 组：Windows 命名管道权限的根因（A2 踩坑）
        var usersGroup = false;
        var usersDetail = "未检测（Docker 未安装）";
        if (dockerCli)
        {
            var whoami = ProcessRunner.FindExecutable("whoami.exe") ?? "whoami";
            var groups = await ProcessRunner.RunAsync(whoami, new[] { "/groups" }, null, null, 3000);
            if (groups.ExitCode == 0)
            {
                usersGroup = groups.Stdout.Contains("docker-users", StringComparison.OrdinalIgnoreCase);
                usersDetail = usersGroup
                    ? "当前令牌已在 docker-users 组"
                    : dockerDaemon
                        ? "当前令牌不在 docker-users 组（本机 Docker 已可用；换账户或需要免 UAC 时加入后重新登录）"
                        : "当前令牌不在 docker-users 组（需要时加入后重新登录）";
            }
            else
            {
                usersDetail = $"whoami /groups 失败：{FirstLine(groups.Text, "无输出")}";
            }
        }

        // 4) 判题镜像
        var imageReady = false;
        var imageDetail = "未检测（守护进程不可用）";
        if (dockerDaemon)
        {
            var inspect = await ProcessRunner.RunAsync(
                dockerExe!,
                new[] { "image", "inspect", DockerImage, "--format", DockerImageInspectFormat },
                null, null, 4000);
            if (inspect.ExitCode == 0 && !string.IsNullOrWhiteSpace(inspect.Stdout))
            {
                imageReady = true;
                imageDetail = $"{DockerImage} 已就绪";
            }
            else
            {
                var raw = FirstLine(inspect.Text, "无输出");
                imageDetail = raw.Contains("No such image", StringComparison.OrdinalIgnoreCase)
                              || raw.Contains("No such object", StringComparison.OrdinalIgnoreCase)
                    ? $"镜像未拉取：先执行 docker pull {DockerImage}"
                    : $"docker image inspect 失败：{raw}";
            }
        }

        // 5) 本机 gcc（LB-5 降级链路）
        var gccOk = false;
        var gccDetail = "未找到 gcc（PATH / C:\\msys64\\ucrt64\\bin 等常见目录）";
        if (gccExe is not null)
        {
            var version = await ProcessRunner.RunAsync(gccExe, new[] { "--version" }, null, null, 3000);
            gccOk = version.ExitCode == 0;
            gccDetail = gccOk
                ? FirstLine(version.Stdout, gccExe)
                : $"gcc --version 失败：{FirstLine(version.Text, "无输出")}";
        }

        // 6) W13 内置 Python（pandas / FastAPI 学习轨道）
        var py = await PythonRuntime.GetAsync();

        // 7) W14 内置 Node.js（JavaScript 学习轨道）
        var node = await NodeRuntime.GetAsync();

        var mode = dockerDaemon && imageReady ? "docker" : gccOk ? "local" : "none";
        var reason = !dockerCli
            ? "Docker 未安装"
            : !dockerDaemon
                ? (dockerDaemonDetail.StartsWith("权限不足", StringComparison.Ordinal)
                    ? "Docker 权限不足"
                    : "Docker 未启动")
                : !imageReady
                    ? $"Docker 缺镜像 {DockerImage}"
                    : "Docker 就绪";

        var summary = mode switch
        {
            "docker" => $"Docker 就绪 · {DockerImage}",
            "local" => $"{reason} · 本机 gcc",
            _ => $"{reason} · 无本机 gcc",
        };
        summary += py.Found && py.PackagesReady ? " · Python 就绪" : " · Python 缺失";
        summary += node.Found ? " · Node 就绪" : " · Node 缺失";

        return new JudgeEnvironmentReport
        {
            DockerCli = dockerCli,
            DockerCliDetail = dockerCliDetail,
            DockerDaemon = dockerDaemon,
            DockerDaemonDetail = dockerDaemonDetail,
            DockerUsersGroup = usersGroup,
            DockerUsersDetail = usersDetail,
            DockerImage = imageReady,
            DockerImageDetail = imageDetail,
            LocalGcc = gccOk,
            LocalGccDetail = gccDetail,
            PythonFound = py.Found,
            PythonVersion = py.Version,
            PythonPackages = py.PackagesReady,
            PythonDetail = py.Detail,
            NodeFound = node.Found,
            NodeVersion = node.Version,
            NodeDetail = node.Detail,
            Mode = mode,
            Summary = summary,
            DockerStatus = reason,
            Checks =
            [
                new("Docker CLI", dockerCli, dockerCliDetail),
                new("守护进程", dockerDaemon, dockerDaemonDetail),
                new("docker-users 组", usersGroup, usersDetail),
                new($"判题镜像 {DockerImage}", imageReady, imageDetail),
                new("本机 gcc（降级链路）", gccOk, gccDetail),
                new("内置 Python（pandas / FastAPI）", py.Found && py.PackagesReady,
                    py.Found ? $"{py.Detail} · {py.Path}" : py.Detail),
                new("内置 Node.js", node.Found,
                    node.Found ? $"{node.Detail} · {node.Path}" : node.Detail),
            ],
        };
    }

    public static string? FindDocker()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        return ProcessRunner.FindExecutable(
            "docker.exe",
            Path.Combine(local, "Programs", "DockerDesktop", "resources", "bin", "docker.exe"),
            Path.Combine(local, "Docker", "Docker", "resources", "bin", "docker.exe"),
            Path.Combine(programFiles, "Docker", "Docker", "resources", "bin", "docker.exe"),
            @"C:\Program Files\Docker\Docker\resources\bin\docker.exe");
    }

    private static string FirstLine(string text, string fallback)
    {
        var line = text.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0);
        if (string.IsNullOrWhiteSpace(line)) return fallback;
        return line.Length > 200 ? line[..200] + "…" : line;
    }

    private static void Log(JudgeEnvironmentReport report)
    {
        Logging.Write("run.log",
            $"judge env: mode={report.Mode} dockerCli={report.DockerCli} daemon={report.DockerDaemon} " +
            $"users={report.DockerUsersGroup} image={report.DockerImage} gcc={report.LocalGcc} | {report.Summary}");
        foreach (var check in report.Checks)
        {
            Logging.Write("run.log", $"judge env: {(check.Ok ? "ok  " : "FAIL")} {check.Name} — {check.Detail}");
        }
    }
}
