using System.Diagnostics;
using System.Runtime.Versioning;

namespace DockSample.Server;

/// <summary>
/// Windows サービスとしての登録・削除（DockSample.Server.exe --install-service / --uninstall-service）。
/// インストーラ（Visual Studio Installer Projects）のカスタム動作から呼ぶ。インストーラには
/// サービスを登録する機能がないので、サーバー自身に持たせている。手で試すときは、管理者のコマンドプロンプトで実行する。
///
/// やること（登録）：サービスの登録（自動起動・落ちたら再起動）、イベントログの出し元の登録、
/// ファイアウォールで待ち受けるポートの受信を許可、サービスの開始。削除はその逆。
/// Windows の標準のコマンド（sc.exe・netsh）を使う（専用のライブラリを足さずに済み、手で同じことをして確かめられるため）
/// </summary>
public static class ServiceInstaller
{
    public const string ServiceName = "DockSampleServer";
    public const string DisplayName = "DockSample Server";

    /// <summary>イベントログ（Windows ログ → Application）の「ソース」に出る名前</summary>
    public const string EventSource = "DockSample Server";

    private const string FirewallRuleName = "DockSample Server";

    /// <summary>出すログ（EventLogSettings.LogName の既定と同じ）</summary>
    private const string EventLogName = "Application";

    // 権限の少ないアカウントで動かす（LocalSystem だと PC の全部を触れてしまうため）。
    // Program Files の読み取りとネットワークの待ち受けはできる。ファイルを書くようになったら、書き込み先（ProgramData など）に権限を付ける
    private const string ServiceAccount = @"NT AUTHORITY\LocalService";

    /// <summary>引数が登録・削除のコマンドなら実行して、終了コードを返す。違えば null（普通にサーバーとして起動する）</summary>
    public static int? TryRun(string[] args)
    {
        var command = args.FirstOrDefault();
        if (command is not ("--install-service" or "--uninstall-service")) return null;

        if (!OperatingSystem.IsWindows())
        {
            Console.Error.WriteLine("Windows services are only supported on Windows.");
            return 1;
        }

        try
        {
            return command == "--install-service" ? Install() : Uninstall();
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e.Message);
            return 1;
        }
    }

    [SupportedOSPlatform("windows")]
    private static int Install()
    {
        var exe = Environment.ProcessPath ?? throw new InvalidOperationException("Could not get the path of this program.");
        // dotnet DockSample.Server.dll で起動すると、ProcessPath は dotnet.exe になり、サービスとして dotnet.exe が登録されてしまう
        if (Path.GetFileNameWithoutExtension(exe).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Run DockSample.Server.exe directly, not through dotnet.");
        var port = ReadPort();

        // 入れ直し・上書きのインストールでは、前のサービスが残っていることがある。いったん消してから登録する
        if (ServiceExists()) RemoveService();

        Exec("sc.exe", "create", ServiceName, "binPath=", $"\"{exe}\"", "start=", "auto",
            "obj=", ServiceAccount, "DisplayName=", DisplayName);
        Exec("sc.exe", "description", ServiceName, "Server for DockSample. Connects to the boards and sends progress to the app.");
        // 落ちたら 5 秒後に再起動する（1 日たったら回数を数え直す）
        Exec("sc.exe", "failure", ServiceName, "reset=", "86400", "actions=", "restart/5000/restart/5000/restart/5000");

        // イベントログの出し元は、管理者でないと登録できない。サービス（LocalService）は管理者ではないので、ここで登録しておく。
        // 同じ名前の出し元が別のログ（System など）に登録されていると、Application に書けずに
        // 「The source … is not registered in log Application」のエラーになるので、消して Application に登録し直す
        if (EventLog.SourceExists(EventSource)
            && !string.Equals(EventLog.LogNameFromSourceName(EventSource, "."), EventLogName, StringComparison.OrdinalIgnoreCase))
        {
            EventLog.DeleteEventSource(EventSource);
        }
        if (!EventLog.SourceExists(EventSource)) EventLog.CreateEventSource(EventSource, EventLogName);

        TryExec("netsh", "advfirewall", "firewall", "delete", "rule", $"name={FirewallRuleName}");
        Exec("netsh", "advfirewall", "firewall", "add", "rule", $"name={FirewallRuleName}",
            "dir=in", "action=allow", "protocol=TCP", $"localport={port}", $"program={exe}");

        Exec("sc.exe", "start", ServiceName);
        Console.WriteLine($"Installed and started the service \"{DisplayName}\" (port {port}).");
        return 0;
    }

    [SupportedOSPlatform("windows")]
    private static int Uninstall()
    {
        // アンインストールは止めない（ここで失敗するとアンインストールそのものが失敗して、消せなくなるため）。
        // 消せなかったものはメッセージに出すだけにする
        if (ServiceExists()) RemoveService();
        TryExec("netsh", "advfirewall", "firewall", "delete", "rule", $"name={FirewallRuleName}");
        try
        {
            if (EventLog.SourceExists(EventSource)) EventLog.DeleteEventSource(EventSource);
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"Could not remove the event log source: {e.Message}");
        }

        Console.WriteLine($"Removed the service \"{DisplayName}\".");
        return 0;
    }

    private static bool ServiceExists() => TryExec("sc.exe", "query", ServiceName) == 0;

    private static void RemoveService()
    {
        TryExec("sc.exe", "stop", ServiceName);   // 止まっていれば失敗するが、それでよい
        WaitUntilStopped();
        TryExec("sc.exe", "delete", ServiceName);
    }

    // sc.exe stop は止まるのを待たずに戻る。動いたまま delete すると「削除の予約」になり、すぐ登録し直せないので、止まるまで待つ
    private static void WaitUntilStopped()
    {
        for (var i = 0; i < 30; i++)
        {
            var output = Capture("sc.exe", "query", ServiceName);
            if (output is null || output.Contains("STOPPED", StringComparison.Ordinal)) return;
            Thread.Sleep(500);
        }
    }

    /// <summary>appsettings.json の Urls から、待ち受けるポートを読む（ファイアウォールで開けるポートを、サーバーの設定と合わせるため）</summary>
    private static int ReadPort()
    {
        var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .Build();
        var urls = config["Urls"] ?? "http://0.0.0.0:5080";
        var first = urls.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[0];
        // 0.0.0.0 や * は Uri として読めないので、ホスト名を置き換えてからポートだけ取り出す
        var normalized = first.Replace("://*", "://localhost", StringComparison.Ordinal).Replace("://+", "://localhost", StringComparison.Ordinal);
        return Uri.TryCreate(normalized, UriKind.Absolute, out var uri) ? uri.Port : 5080;
    }

    /// <summary>コマンドを実行する。失敗したら（終了コードが 0 でなければ）例外</summary>
    private static void Exec(string fileName, params string[] args)
    {
        var (code, output) = Start(fileName, args);
        if (code != 0)
            throw new InvalidOperationException($"{fileName} {string.Join(' ', args)} failed ({code}): {output.Trim()}");
    }

    /// <summary>コマンドを実行して、終了コードを返す（失敗してもよいとき）</summary>
    private static int TryExec(string fileName, params string[] args) => Start(fileName, args).ExitCode;

    private static (int ExitCode, string Output) Start(string fileName, string[] args)
    {
        var info = new ProcessStartInfo(fileName)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        // ArgumentList は空白や " を含む引数を正しく囲んで渡す（binPath= の "C:\Program Files\..." など）
        foreach (var a in args) info.ArgumentList.Add(a);

        using var process = Process.Start(info) ?? throw new InvalidOperationException($"Could not start {fileName}.");
        var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output);
    }

    private static string? Capture(string fileName, params string[] args)
    {
        var info = new ProcessStartInfo(fileName) { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
        foreach (var a in args) info.ArgumentList.Add(a);
        using var process = Process.Start(info);
        if (process is null) return null;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode == 0 ? output : null;
    }
}
