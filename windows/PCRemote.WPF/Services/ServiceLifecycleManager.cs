using System.Diagnostics;
using System.ServiceProcess;
using PCRemote.Core.Logging;

namespace PCRemote.WPF.Services;

internal enum ServiceLifecycleState
{
    Unknown,
    Running,
    Stopped,
    Disabled,
    Starting,
    Restarting
}

internal sealed record ServiceSnapshot(
    ServiceLifecycleState State,
    ServiceControllerStatus? Status,
    ServiceStartMode? StartType,
    bool IsInstalled);

internal static class ServiceLifecycleManager
{
    public const string ServiceName = "PCRemoteService";

    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(15);

    public static ServiceSnapshot GetSnapshot()
    {
        try
        {
            using var controller = new ServiceController(ServiceName);
            controller.Refresh();

            var status = controller.Status;
            var startType = controller.StartType;

            return new ServiceSnapshot(
                MapState(status, startType),
                status,
                startType,
                IsInstalled: true);
        }
        catch (InvalidOperationException)
        {
            return new ServiceSnapshot(ServiceLifecycleState.Unknown, null, null, IsInstalled: false);
        }
        catch
        {
            return new ServiceSnapshot(ServiceLifecycleState.Unknown, null, null, IsInstalled: true);
        }
    }

    public static void ExecutePrimaryAction(FileLogger logger)
    {
        var snapshot = GetSnapshot();
        LogSnapshot(logger, "Primary service action requested.", snapshot);

        if (!snapshot.IsInstalled)
            throw new InvalidOperationException($"Service {ServiceName} is not installed.");

        switch (snapshot.State)
        {
            case ServiceLifecycleState.Running:
                RestartRunningService(logger);
                break;

            case ServiceLifecycleState.Stopped:
                StartStoppedOrDisabledService(logger, snapshot);
                break;

            case ServiceLifecycleState.Disabled:
                StartStoppedOrDisabledService(logger, snapshot);
                break;

            default:
                throw new InvalidOperationException(
                    $"Service action is not supported for state {snapshot.State}.");
        }

        var after = GetSnapshot();
        LogSnapshot(logger, "Primary service action finished.", after);

        if (after.State != ServiceLifecycleState.Running)
        {
            throw new InvalidOperationException(
                $"Service did not reach the running state. Final state: {after.State}, status: {after.Status}, start type: {after.StartType}.");
        }
    }

    public static void StopService(FileLogger logger)
    {
        var snapshot = GetSnapshot();
        LogSnapshot(logger, "Stop service requested.", snapshot);

        if (!snapshot.IsInstalled)
            throw new InvalidOperationException($"Service {ServiceName} is not installed.");

        using var controller = OpenController();
        controller.Refresh();

        if (controller.Status == ServiceControllerStatus.Stopped)
        {
            logger.Log("Stop service skipped because the service is already stopped.");
            return;
        }

        if (controller.Status == ServiceControllerStatus.StopPending)
        {
            controller.WaitForStatus(ServiceControllerStatus.Stopped, StopTimeout);
            return;
        }

        if (!controller.CanStop)
            throw new InvalidOperationException($"Service {ServiceName} cannot be stopped.");

        controller.Stop();
        controller.WaitForStatus(ServiceControllerStatus.Stopped, StopTimeout);

        var after = GetSnapshot();
        LogSnapshot(logger, "Stop service finished.", after);
    }

    private static void RestartRunningService(FileLogger logger)
    {
        using var controller = OpenController();
        controller.Refresh();

        if (controller.Status == ServiceControllerStatus.StopPending)
            controller.WaitForStatus(ServiceControllerStatus.Stopped, StopTimeout);

        if (controller.Status == ServiceControllerStatus.Running)
        {
            if (!controller.CanStop)
                throw new InvalidOperationException($"Service {ServiceName} cannot be stopped for restart.");

            controller.Stop();
            controller.WaitForStatus(ServiceControllerStatus.Stopped, StopTimeout);
        }

        controller.Refresh();
        controller.Start();
        controller.WaitForStatus(ServiceControllerStatus.Running, StartTimeout);

        logger.Log("Service restart completed through ServiceController.");
    }

    private static void StartStoppedOrDisabledService(FileLogger logger, ServiceSnapshot snapshot)
    {
        if (snapshot.State == ServiceLifecycleState.Disabled)
        {
            logger.Log("Service is disabled. Restoring startup type to Automatic before start.");
            EnsureAutomaticStartType(logger);
        }

        using var controller = OpenController();
        controller.Refresh();

        if (controller.Status == ServiceControllerStatus.StopPending)
            controller.WaitForStatus(ServiceControllerStatus.Stopped, StopTimeout);

        if (controller.Status != ServiceControllerStatus.Running)
        {
            controller.Start();
            controller.WaitForStatus(ServiceControllerStatus.Running, StartTimeout);
        }

        logger.Log("Service start completed through ServiceController.");
    }

    private static void EnsureAutomaticStartType(FileLogger logger)
    {
        var result = RunScCommand($"config \"{ServiceName}\" start= auto");
        logger.Log(
            $"SC config result | ExitCode={result.ExitCode} | StdOut={TrimForLog(result.StdOut)} | StdErr={TrimForLog(result.StdErr)}");

        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"Unable to restore automatic startup for {ServiceName}. Exit code: {result.ExitCode}. {TrimForLog(result.StdErr)}");
        }
    }

    private static ServiceController OpenController()
    {
        return new ServiceController(ServiceName);
    }

    private static ServiceLifecycleState MapState(ServiceControllerStatus status, ServiceStartMode startType)
    {
        if (startType == ServiceStartMode.Disabled)
            return ServiceLifecycleState.Disabled;

        return status switch
        {
            ServiceControllerStatus.Running or
            ServiceControllerStatus.StartPending or
            ServiceControllerStatus.ContinuePending => ServiceLifecycleState.Running,

            ServiceControllerStatus.Stopped or
            ServiceControllerStatus.StopPending or
            ServiceControllerStatus.Paused or
            ServiceControllerStatus.PausePending => ServiceLifecycleState.Stopped,

            _ => ServiceLifecycleState.Unknown
        };
    }

    private static void LogSnapshot(FileLogger logger, string prefix, ServiceSnapshot snapshot)
    {
        logger.Log(
            $"{prefix} State={snapshot.State}; Status={snapshot.Status?.ToString() ?? "null"}; StartType={snapshot.StartType?.ToString() ?? "null"}; Installed={snapshot.IsInstalled}.");
    }

    private static ScCommandResult RunScCommand(string arguments)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "sc.exe",
            Arguments = arguments,
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Failed to start sc.exe.");

        var stdout = process.StandardOutput.ReadToEnd();
        var stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();

        return new ScCommandResult(process.ExitCode, stdout, stderr);
    }

    private static string TrimForLog(string value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? "-"
            : value.Replace(Environment.NewLine, " ").Trim();
    }

    private sealed record ScCommandResult(int ExitCode, string StdOut, string StdErr);
}
