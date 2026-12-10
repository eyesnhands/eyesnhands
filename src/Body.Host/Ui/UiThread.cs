namespace Body.Host.Ui;

/// <summary>The one thread that owns every window the owner sees.</summary>
internal sealed class UiThread
{
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _ready = new();
    private SynchronizationContext? _ctx;
    private ApplicationContext? _app;

    public UiThread(Func<ApplicationContext> build)
    {
        _thread = new Thread(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            _ctx = SynchronizationContext.Current;
            _app = build();
            _ready.Set();
            Application.Run(_app);
        })
        {
            IsBackground = false,
            Name = "eyesNhands UI",
        };
        _thread.SetApartmentState(ApartmentState.STA);
    }

    public void Start()
    {
        _thread.Start();
        _ready.Wait();
    }

    public void Post(Action a)
    {
        if (_ctx is null) return;
        _ctx.Post(_ =>
        {
            try { a(); } catch (Exception) { /* a window that is closing; nothing to do */ }
        }, null);
    }

    public T Invoke<T>(Func<T> f)
    {
        if (_ctx is null) return default!;
        if (Thread.CurrentThread == _thread) return f();
        T result = default!;
        Exception? error = null;
        _ctx.Send(_ => { try { result = f(); } catch (Exception e) { error = e; } }, null);
        if (error is not null) throw error;
        return result;
    }

    public bool IsUiThread => Thread.CurrentThread == _thread;

    public void Quit() => Post(() => _app?.ExitThread());

    public void Join(TimeSpan timeout) => _thread.Join(timeout);
}
