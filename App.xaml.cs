using System;
using System.Windows;
using System.Diagnostics;
using System.Runtime;
using System.Threading;
using System.IO;
using System.Threading.Tasks;

namespace VersuzMusicPlanner;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        // 1.5.22: warme serverplanner. RotationOne.Server houdt één verborgen Server Client
        // in leven zodat het grote .vmp-project maar één keer hoeft te worden geladen. Nieuwe
        // planningjobs worden daarna via stdin aangeboden en hergebruiken dezelfde planner/indexen.
        if (VersuzMusicPlanner.Services.ServerClientMode1516.IsPlanningHost)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            base.OnStartup(e);
            ApplyGlobalPerformanceProfile();
            InstallCrashGuards();
            StartPlanningHost1519();
            return;
        }

        // Compatibiliteitsfallback: één los planning-workerproces voor één job.
        if (VersuzMusicPlanner.Services.ServerClientMode1516.IsPlanningWorker)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            base.OnStartup(e);
            ApplyGlobalPerformanceProfile();
            InstallCrashGuards();
            StartPlanningWorker1516();
            return;
        }

        // 1.5.02: geïsoleerde hook-worker. Deze route opent expres geen login of hoofdvenster.
        // Een native decoder/encodercrash kan daardoor nooit het hoofdproces van Rotation One meenemen.
        if (VersuzMusicPlanner.Services.HookIsolationWorker1502.IsWorkerInvocation(e.Args))
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            base.OnStartup(e);
            var code = VersuzMusicPlanner.Services.HookIsolationWorker1502.RunWorker(e.Args[1], e.Args[2]);
            Shutdown(code);
            return;
        }

        // Alleen het normale hoofdproces toont de splash. De hook-worker blijft volledig onzichtbaar.
        try { new SplashScreen("Assets/RotationOneSplash.png").Show(autoClose: true); } catch { }

        // A modal login window is the only open window at startup. With the default
        // OnLastWindowClose mode, closing it after a successful login can shut down
        // the entire application before MainWindow is shown. Keep startup explicit.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        base.OnStartup(e);

        ApplyGlobalPerformanceProfile();
        InstallCrashGuards();

        try
        {
            var login = new LoginWindow();
            var accepted = login.ShowDialog() == true && login.AuthenticatedUser is not null;
            if (!accepted)
            {
                Shutdown();
                return;
            }

            var main = new MainWindow(login.AuthenticatedUser!);
            MainWindow = main;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            main.Show();
            main.Activate();

            // 1.5.38: realtime updatekanaal + HTTP fallback. Vanaf dit moment kan de
            // server alle geopende clients onmiddellijk waarschuwen voor een nieuwe release.
            _ = VersuzMusicPlanner.Services.ClientUpdateService1536.StartAsync();

            if (!VersuzMusicPlanner.Services.RemoteClientService1505.IsRemoteSession)
            {
                _ = RunStandaloneAutoUpdateAsync(main);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"De applicatie kon na het aanmelden niet worden geopend.\n\n{ex.Message}",
                "Opstartfout",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    private async System.Threading.Tasks.Task RunStandaloneAutoUpdateAsync(Window owner)
    {
        try
        {
            var service = new VersuzMusicPlanner.Services.SelfUpdateService();
            var result = await service.TryBackgroundCheckAsync().ConfigureAwait(false);
            if (result is null || !result.UpdateAvailable) return;

            var cfg = service.LoadConfig();
            if (cfg.AutoInstallOnStartup)
            {
                var zipPath = await service.DownloadAndVerifyZipAsync(result.Manifest, cfg.FeedUrl).ConfigureAwait(false);
                VersuzMusicPlanner.Services.SelfUpdateService.StageAndLaunchUpdater(zipPath);
                await Dispatcher.InvokeAsync(() => Shutdown());
                return;
            }

            await Dispatcher.InvokeAsync(() =>
            {
                if (!owner.IsLoaded) return;
                var dialog = new SelfUpdateWindow(result) { Owner = owner };
                dialog.ShowDialog();
            });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Auto-update check failed: {ex.Message}");
        }
    }

    private void StartPlanningWorker1516()
    {
        try
        {
            var user = new VersuzMusicPlanner.Models.UserAccount
            {
                UserName = "SERVER-PLANNER",
                DisplayName = "Rotation One Server Planner",
                Enabled = true,
                IsAdministrator = true
            };
            var main = new MainWindow(user)
            {
                ShowInTaskbar = false,
                WindowState = WindowState.Minimized,
                Opacity = 0,
                Width = 1,
                Height = 1
            };
            MainWindow = main;
            main.Show();
            main.Hide();
            main.Dispatcher.BeginInvoke(new Action(async () =>
            {
                var exitCode = 1;
                try
                {
                    var result = await main.ExecuteServerPlanningWorker1516Async(VersuzMusicPlanner.Services.ServerClientMode1516.PlanningJobPath);
                    exitCode = result.Success ? 0 : 2;
                }
                catch (Exception ex)
                {
                    TryWriteCrashLog("SERVER-PLANNER", ex);
                    exitCode = 3;
                }
                finally
                {
                    try { main.PreparePlanningWorkerShutdown1516(); main.Close(); } catch { }
                    Shutdown(exitCode);
                }
            }));
        }
        catch (Exception ex)
        {
            TryWriteCrashLog("SERVER-PLANNER-START", ex);
            Shutdown(4);
        }
    }

    private void StartPlanningHost1519()
    {
        try
        {
            var user = new VersuzMusicPlanner.Models.UserAccount
            {
                UserName = "SERVER-PLANNER-HOST",
                DisplayName = "Rotation One Warm Server Planner",
                Enabled = true,
                IsAdministrator = true
            };
            var main = new MainWindow(user)
            {
                ShowInTaskbar = false,
                WindowState = WindowState.Minimized,
                Opacity = 0,
                Width = 1,
                Height = 1
            };
            MainWindow = main;
            main.Show();
            main.Hide();

            main.Dispatcher.BeginInvoke(new Action(async () =>
            {
                try
                {
                    await main.PreparePlanningHost1519Async(VersuzMusicPlanner.Services.ServerClientMode1516.PlanningHostProjectPath);
                    // READY is intentionally written to stdout: the server redirects it and can
                    // distinguish a loaded/warm host from a process that merely exists.
                    Console.Out.WriteLine("ROTATIONONE_PLANNER_HOST_READY");
                    Console.Out.Flush();

                    while (true)
                    {
                        string? jobPath;
                        try { jobPath = await Console.In.ReadLineAsync(); }
                        catch { break; }
                        if (string.IsNullOrWhiteSpace(jobPath))
                        {
                            if (jobPath is null) break;
                            continue;
                        }
                        if (jobPath.Equals("__EXIT__", StringComparison.OrdinalIgnoreCase)) break;

                        try
                        {
                            await main.ExecuteServerPlanningWorker1516Async(jobPath.Trim(), reuseLoadedProject1519: true);
                        }
                        catch (Exception ex)
                        {
                            TryWriteCrashLog("SERVER-PLANNER-HOST-JOB", ex);
                        }
                    }
                }
                catch (Exception ex)
                {
                    TryWriteCrashLog("SERVER-PLANNER-HOST", ex);
                }
                finally
                {
                    try { main.PreparePlanningWorkerShutdown1516(); main.Close(); } catch { }
                    Shutdown();
                }
            }));
        }
        catch (Exception ex)
        {
            TryWriteCrashLog("SERVER-PLANNER-HOST-START", ex);
            Shutdown(5);
        }
    }

    private static void ApplyGlobalPerformanceProfile()
    {
        try
        {
            var logicalCores = Math.Max(1, Environment.ProcessorCount);
            ThreadPool.GetMinThreads(out var worker, out var io);
            var desiredWorkers = Math.Min(64, Math.Max(8, logicalCores * 2));
            var desiredIo = Math.Min(32, Math.Max(4, logicalCores));
            ThreadPool.SetMinThreads(Math.Max(worker, desiredWorkers), Math.Max(io, desiredIo));

            // 1.5.01: Interactive is safer for a long-running desktop application.
            // SustainedLowLatency can postpone expensive collections for too long during
            // bulk audio analysis. Planner/hook batches temporarily switch to Batch themselves.
            GCSettings.LatencyMode = GCLatencyMode.Interactive;

            using var process = Process.GetCurrentProcess();
            try { process.PriorityClass = ProcessPriorityClass.AboveNormal; }
            catch { /* Some Windows policies do not allow changing priority. */ }
        }
        catch
        {
            // Performance tuning must never prevent the application from starting.
        }
    }

    private void InstallCrashGuards()
    {
        DispatcherUnhandledException += (_, args) =>
        {
            TryWriteCrashLog("UI", args.Exception);
            if (args.Exception is OutOfMemoryException) return;
            try
            {
                MessageBox.Show(
                    "Rotation One heeft een fout in een schermactie opgevangen en blijft actief.\n\n" +
                    args.Exception.Message +
                    "\n\nDe technische details zijn in de lokale logmap opgeslagen.",
                    "Rotation One – fout opgevangen",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                args.Handled = true;
            }
            catch { }
        };

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            TryWriteCrashLog("TASK", args.Exception);
            args.SetObserved();
        };

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex) TryWriteCrashLog("FATAL", ex);
        };
    }

    private static void TryWriteCrashLog(string kind, Exception ex)
    {
        try
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VersuzMusicPlanner", "Logs");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "rotationone-errors.log");
            var hookDiagnostics = VersuzMusicPlanner.Services.HookJobRuntime1501.DiagnosticSummary();
            File.AppendAllText(path, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {kind}\r\n{hookDiagnostics}\r\n{ex}\r\n\r\n");
        }
        catch { }
    }

}
