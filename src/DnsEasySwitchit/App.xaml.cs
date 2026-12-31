using System.Windows;
using System.Windows.Threading;
using DnsEasySwitchit.Services;

namespace DnsEasySwitchit;

public partial class App : Application
{
    private const string SingleInstanceMutexName = "Local\\DnsEasySwitchit.SingleInstance";

    private Mutex? _singleInstanceMutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        _singleInstanceMutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out var createdNew);

        if (!createdNew)
        {
            MessageBox.Show(
                "DNS Easy Switchit ya está en ejecución.\n\nUsa la ventana abierta o ciérrala antes de iniciar otra instancia.",
                "DNS Easy Switchit",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown();
            return;
        }

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        AppLog.Info("La aplicación se inició.");

        base.OnStartup(e);

        // La ventana se crea aquí (no mediante StartupUri) para que el control de
        // instancia única y los manejadores globales existan antes que la interfaz.
        var window = new MainWindow();
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        AppLog.Info("La aplicación se cerró.");

        try
        {
            _singleInstanceMutex?.ReleaseMutex();
        }
        catch (ApplicationException)
        {
            // El mutex ya no pertenece al subproceso actual; da igual al salir.
        }

        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        AppLog.Error("Excepción no controlada en la interfaz.", e.Exception);

        MessageBox.Show(
            "Ocurrió un error inesperado y la operación no se completó.\n\n" +
            "La aplicación puede seguir abierta. Si el problema persiste, ciérrala y vuelve a abrirla.\n" +
            "Quedó una copia del error en el registro de diagnóstico.",
            "DNS Easy Switchit",
            MessageBoxButton.OK,
            MessageBoxImage.Error);

        e.Handled = true;
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
        {
            AppLog.Error($"Excepción no controlada de dominio (terminando: {e.IsTerminating}).", exception);
        }
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        AppLog.Error("Excepción no observada en una tarea en segundo plano.", e.Exception);
        e.SetObserved();
    }
}
